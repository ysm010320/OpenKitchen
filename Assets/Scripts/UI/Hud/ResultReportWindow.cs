using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;

namespace Simulation
{
    /// <summary>
    /// 결과 보고서 창(2026-11-19 새 디자인). 예전 결과 씬의 큰 흰 판(ResultSceneReportController)을 대신합니다.
    /// - HudWindow 모양(밝게/어둡게, TMP). 위쪽에 제목·시간 칩·페이지 탭(주문/매출/메뉴/돌발상황).
    /// - 페이지마다 큰 달성률 숫자 + 진행 막대 + 숫자 칸, 주의 줄(주황), 실패 줄(빨강).
    /// - 아래 "이전"·"다음(마지막은 메인메뉴)" 버튼. 오른손 컨트롤러 A 로도 다음으로 넘어갑니다.
    /// - 몸을 따라갑니다(HudBodyFollow, 머리 1.4m 앞).
    /// </summary>
    public sealed class ResultReportWindow : MonoBehaviour
    {
        private const float Width = 760f;
        private const float Height = 520f;
        private const float Pad = 24f;
        private const float PageTop = 130f;
        private const float PageHeight = 310f;
        private const float Distance = 1.4f;
        private const float CenterDrop = 0.05f;
        private const float Scale = 0.0013f;
        private const int MaxMenuRows = 5;
        private const int MaxFailureRows = 4;
        private const string MainMenuSceneName = "MainMenu";

        private static readonly string[] PageNames = { "주문", "매출", "메뉴", "돌발상황" };

        private HudWindow window;
        private readonly HudBodyFollow follow = new HudBodyFollow();
        private bool placed;

        private readonly List<RectTransform> pages = new List<RectTransform>();
        private readonly List<Image> tabFaces = new List<Image>();
        private readonly List<TextMeshProUGUI> tabLabels = new List<TextMeshProUGUI>();
        private TextMeshProUGUI pageText;
        private TextMeshProUGUI nextLabel;
        private GameObject prevButton;
        private int currentPage;

        private bool aWasPressed;
        private bool waitingForARelease = true;
        private bool leaving;

        /// <summary>결과로 창을 만듭니다. report 가 null 이면 "결과 데이터가 없어요"만 보여 줍니다.</summary>
        public static ResultReportWindow Show(SimulationResultReport report)
        {
            ResultReportWindow host = new GameObject("ResultReport").AddComponent<ResultReportWindow>();
            host.Build(report);
            return host;
        }

        private void OnDestroy()
        {
            if (window != null) Destroy(window.gameObject);
        }

        // ───────────── 만들기 ─────────────

        private void Build(SimulationResultReport report)
        {
            window = HudWindow.Create("ResultReportWindow", new Vector2(Width, Height));
            RectTransform panel = window.Content;

            string title = report == null || string.IsNullOrWhiteSpace(report.restaurantName)
                ? "결과 보고서"
                : $"{report.restaurantName} 결과 보고서";
            window.AddText(panel, new Rect(Pad, 16f, Width - Pad * 2f - 240f, 36f), title, 26f,
                HudTheme.Role.Title, TextAlignmentOptions.MidlineLeft, true);
            if (report != null && !string.IsNullOrWhiteSpace(report.location))
            {
                window.AddText(panel, new Rect(Pad, 50f, Width - Pad * 2f - 240f, 22f), report.location, 14f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
            }

            if (report == null)
            {
                window.AddText(panel, new Rect(Pad, PageTop, Width - Pad * 2f, 60f), "시뮬레이션 결과 데이터가 없어요", 20f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.Center);
                BuildFooter(panel, 1);
                window.AttachInput();
                ShowPage(0);
                return;
            }

            string meta = string.IsNullOrWhiteSpace(report.timeSlotLabel)
                ? FormatPlaySeconds(report.playSeconds)
                : $"{report.timeSlotLabel} · {FormatPlaySeconds(report.playSeconds)}";
            Image metaChip = window.AddImage(panel, new Rect(Width - Pad - 230f, 20f, 230f, 30f), HudTheme.Role.Row, 15);
            window.AddText(metaChip.rectTransform, new Rect(8f, 0f, 214f, 30f), meta, 14f, HudTheme.Role.TextSub,
                TextAlignmentOptions.Center, true);

            float tabX = Pad;
            for (int i = 0; i < PageNames.Length; i++)
            {
                int index = i;
                float tabWidth = PageNames[i].Length > 2 ? 104f : 76f;
                Button tab = window.AddButton(panel, new Rect(tabX, 84f, tabWidth, 34f), PageNames[i], 15f,
                    HudTheme.Role.Row, HudTheme.Role.TextSub, 17, () => ShowPage(index));
                tabFaces.Add((Image)tab.targetGraphic);
                tabLabels.Add(tab.GetComponentInChildren<TextMeshProUGUI>());
                tabX += tabWidth + 8f;
            }

            BuildOrdersPage(panel, report);
            BuildRevenuePage(panel, report);
            BuildMenusPage(panel, report);
            BuildIncidentsPage(panel, report);
            BuildFooter(panel, pages.Count);

            window.AttachInput();
            ShowPage(0);
        }

        private void BuildOrdersPage(RectTransform panel, SimulationResultReport report)
        {
            RectTransform page = NewPage(panel, "OrdersPage");
            float rate = Rate(report.completedOrders, report.totalOrders);
            float y = AddKpi(page, "주문 달성률", rate,
                $"받은 주문 {report.totalOrders:N0}건 중 {report.completedOrders:N0}건 완료");
            y = AddStats(page, y, new[]
            {
                ("생성 예정 손님", $"{report.plannedGuestCount:N0}명"),
                ("전체 주문", $"{report.totalOrders:N0}건"),
                ("완료", $"{report.completedOrders:N0}건"),
                ("미완료·실패", $"{report.failedOrders:N0}건")
            });

            if (report.endedByTimeLimit)
            {
                int missedTeams = Mathf.Max(0, report.plannedTeamCount - report.arrivedTeamCount);
                int missedGuests = Mathf.Max(0, report.plannedGuestCount - report.arrivedGuestCount);
                y = AddNote(page, y, missedTeams > 0
                    ? $"운영시간 종료로 입장하지 못한 손님 {missedGuests}명 ({missedTeams}팀)"
                    : "운영시간 종료로 시뮬레이션을 마쳤어요", false);
            }

            if (report.lostGuestCount > 0)
                AddNote(page, y, $"대기 중 돌아간 손님 {report.lostGuestCount}명 ({report.lostTeamCount}팀)", false);
        }

        private void BuildRevenuePage(RectTransform panel, SimulationResultReport report)
        {
            RectTransform page = NewPage(panel, "RevenuePage");
            int lost = Mathf.Max(0, report.expectedRevenue - report.actualRevenue);
            float rate = Rate(report.actualRevenue, report.expectedRevenue);
            float y = AddKpi(page, "매출 달성률", rate,
                $"예상 {report.expectedRevenue:N0}원 중 {report.actualRevenue:N0}원");
            y = AddStats(page, y, new[]
            {
                ("예상 매출(받은 주문)", $"{report.expectedRevenue:N0}원"),
                ("실제 매출", $"{report.actualRevenue:N0}원"),
                ("놓친 매출", $"{lost:N0}원")
            });
            if (lost > 0) AddNote(page, y, "식사를 마치기 전에 끝났거나 실패한 주문은 매출에 넣지 않았어요", false);
        }

        private void BuildMenusPage(RectTransform panel, SimulationResultReport report)
        {
            RectTransform page = NewPage(panel, "MenusPage");
            float inner = Width - Pad * 2f;
            window.AddText(page, new Rect(0f, 0f, inner, 24f), "메뉴별 매출 달성률", 15f, HudTheme.Role.TextSub,
                TextAlignmentOptions.MidlineLeft);

            List<SimulationMenuResult> menus = report.menus ?? new List<SimulationMenuResult>();
            if (menus.Count == 0)
            {
                window.AddText(page, new Rect(0f, 40f, inner, 40f), "주문 데이터가 없어요", 18f, HudTheme.Role.TextSub,
                    TextAlignmentOptions.Center);
                return;
            }

            float y = 30f;
            int shown = Mathf.Min(menus.Count, MaxMenuRows);
            for (int i = 0; i < shown; i++)
            {
                SimulationMenuResult menu = menus[i];
                bool hasRevenue = menu.expectedRevenue > 0;
                float rate = hasRevenue ? Rate(menu.revenue, menu.expectedRevenue) : Rate(menu.completedCount, menu.orderCount);
                float avg = menu.orderCount > 0 ? menu.totalCookSeconds / menu.orderCount : 0f;
                string cook = menu.cookTimeInMinutes ? $"{avg / 60f:0.#}분" : $"{avg:0.#}초";
                float fail = Rate(menu.failedCount, menu.orderCount);
                string amounts = hasRevenue
                    ? $"{menu.revenue:N0} / {menu.expectedRevenue:N0}원"
                    : $"완료 {menu.completedCount} / 주문 {menu.orderCount}건";

                Image row = window.AddImage(page, new Rect(0f, y, inner, 50f), HudTheme.Role.Row, 12);
                TextMeshProUGUI name = window.AddText(row.rectTransform, new Rect(12f, 2f, 180f, 30f), menu.menuName, 17f,
                    HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft, true);
                OneLine(name);
                TextMeshProUGUI detail = window.AddText(row.rectTransform, new Rect(196f, 4f, inner - 196f - 90f, 26f),
                    $"{menu.orderCount}건 · 평균 조리 {cook} · 실패율 {fail:0.#}% · {amounts}", 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
                OneLine(detail);
                window.AddText(row.rectTransform, new Rect(inner - 86f, 2f, 74f, 30f), $"{rate:0.#}%", 17f,
                    HudTheme.Role.Number, TextAlignmentOptions.MidlineRight, true);
                AddBar(row.rectTransform, new Rect(12f, 36f, inner - 24f, 5f), rate);
                y += 56f;
            }

            if (menus.Count > shown)
                window.AddText(page, new Rect(0f, y, inner, 22f), $"외 {menus.Count - shown}개 메뉴", 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineRight);
        }

        private void BuildIncidentsPage(RectTransform panel, SimulationResultReport report)
        {
            RectTransform page = NewPage(panel, "IncidentsPage");
            int total = report.resolvedComplaints + report.failedComplaints;
            float rate = Rate(report.resolvedComplaints, total);
            float y = AddKpi(page, "돌발상황 대처율", rate,
                $"{total:N0}번 중 {report.resolvedComplaints:N0}번 해결");
            y = AddStats(page, y, new[]
            {
                ("발생", $"{total:N0}번"),
                ("해결", $"{report.resolvedComplaints:N0}번"),
                ("실패", $"{report.failedComplaints:N0}번")
            });

            List<string> failures = report.failureMessages ?? new List<string>();
            int shown = Mathf.Min(failures.Count, MaxFailureRows);
            for (int i = 0; i < shown; i++) y = AddNote(page, y, failures[i], true);
            if (failures.Count > shown)
                window.AddText(page, new Rect(0f, y, Width - Pad * 2f, 22f), $"외 {failures.Count - shown}건", 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineRight);
        }

        private void BuildFooter(RectTransform panel, int pageCount)
        {
            float y = Height - Pad - 44f;
            window.AddImage(panel, new Rect(Pad, y - 14f, Width - Pad * 2f, 1f), HudTheme.Role.Line, 0);
            pageText = window.AddText(panel, new Rect(Pad, y, 200f, 44f), "", 15f, HudTheme.Role.TextSub,
                TextAlignmentOptions.MidlineLeft);

            prevButton = window.AddButton(panel, new Rect(Width - Pad - 200f - 12f - 110f, y, 110f, 44f), "이전", 17f,
                HudTheme.Role.Row, HudTheme.Role.Text, 22, PreviousPage).gameObject;
            Button next = window.AddButton(panel, new Rect(Width - Pad - 200f, y, 200f, 44f), "다음", 17f,
                HudTheme.Role.AccentFill, HudTheme.Role.OnAccent, 22, NextPage);
            nextLabel = next.GetComponentInChildren<TextMeshProUGUI>();
            nextLabel.rectTransform.anchoredPosition = new Vector2(20f, 0f);
            window.AddIcon(next.GetComponent<RectTransform>(), new Rect(40f, 8f, 25f, 28f), ControllerIcons.Button.A,
                HudTheme.Role.OnAccent);

            if (pageCount <= 1) prevButton.SetActive(false);
        }

        // ───────────── 페이지 조각 ─────────────

        private RectTransform NewPage(RectTransform panel, string pageName)
        {
            RectTransform page = window.AddGroup(panel, new Rect(Pad, PageTop, Width - Pad * 2f, PageHeight), pageName);
            pages.Add(page);
            return page;
        }

        /// <summary>큰 달성률 숫자 + 설명 + 진행 막대. 다음 요소를 놓을 y 를 돌려줍니다.</summary>
        private float AddKpi(RectTransform page, string label, float rate, string detail)
        {
            float inner = Width - Pad * 2f;
            window.AddText(page, new Rect(0f, 0f, inner, 22f), label, 15f, HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
            window.AddText(page, new Rect(0f, 22f, 170f, 60f), $"{rate:0.#}%", 46f, HudTheme.Role.Number,
                TextAlignmentOptions.MidlineLeft, true);
            window.AddText(page, new Rect(176f, 22f, inner - 176f, 60f), detail, 16f, HudTheme.Role.TextSub,
                TextAlignmentOptions.MidlineLeft);
            AddBar(page, new Rect(0f, 88f, inner, 12f), rate);
            return 116f;
        }

        private float AddStats(RectTransform page, float y, (string label, string value)[] stats)
        {
            float inner = Width - Pad * 2f;
            float gap = 10f;
            float boxWidth = (inner - gap * (stats.Length - 1)) / stats.Length;
            for (int i = 0; i < stats.Length; i++)
            {
                Image box = window.AddImage(page, new Rect(i * (boxWidth + gap), y, boxWidth, 72f), HudTheme.Role.Row, 12);
                window.AddText(box.rectTransform, new Rect(12f, 8f, boxWidth - 24f, 20f), stats[i].label, 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
                // 글자 상자는 한 줄 높이(글자 크기의 약 1.5배)보다 높아야 말줄임 설정이 줄을 숨기지 않습니다.
                TextMeshProUGUI value = window.AddText(box.rectTransform, new Rect(12f, 28f, boxWidth - 24f, 38f),
                    stats[i].value, 22f, HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft, true);
                OneLine(value);
            }
            return y + 72f + 12f;
        }

        /// <summary>주의(주황) 또는 실패(빨강) 한 줄을 붙이고 다음 y 를 돌려줍니다.</summary>
        private float AddNote(RectTransform page, float y, string message, bool danger)
        {
            float inner = Width - Pad * 2f;
            Image row = window.AddImage(page, new Rect(0f, y, inner, 32f),
                danger ? HudTheme.Role.DangerFill : HudTheme.Role.WarnFill, 10);
            TextMeshProUGUI text = window.AddText(row.rectTransform, new Rect(12f, 0f, inner - 24f, 32f), message, 14f,
                danger ? HudTheme.Role.OnDanger : HudTheme.Role.OnWarn, TextAlignmentOptions.MidlineLeft);
            OneLine(text);
            return y + 32f + 6f;
        }

        private void AddBar(RectTransform parent, Rect rect, float rate)
        {
            int radius = Mathf.Max(1, Mathf.RoundToInt(rect.height / 2f));
            Image track = window.AddImage(parent, rect, HudTheme.Role.Line, radius);
            float width = Mathf.Max(rect.height, rect.width * Mathf.Clamp01(rate / 100f));
            window.AddImage(track.rectTransform, new Rect(0f, 0f, width, rect.height), HudTheme.Role.Number, radius);
        }

        private static void OneLine(TextMeshProUGUI label)
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static float Rate(float part, float whole)
        {
            return whole <= 0f ? 0f : part * 100f / whole;
        }

        private static string FormatPlaySeconds(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{total / 60}분 {total % 60}초";
        }

        // ───────────── 넘기기 ─────────────

        private void ShowPage(int index)
        {
            currentPage = Mathf.Clamp(index, 0, Mathf.Max(0, pages.Count - 1));
            for (int i = 0; i < pages.Count; i++) pages[i].gameObject.SetActive(i == currentPage);
            for (int i = 0; i < tabFaces.Count; i++)
            {
                bool on = i == currentPage;
                window.SetRole(tabFaces[i], on ? HudTheme.Role.AccentFill : HudTheme.Role.Row);
                window.SetRole(tabLabels[i], on ? HudTheme.Role.OnAccent : HudTheme.Role.TextSub);
            }

            int count = Mathf.Max(1, pages.Count);
            bool last = currentPage >= count - 1;
            if (pageText != null) pageText.text = $"{currentPage + 1} / {count}";
            if (nextLabel != null) nextLabel.text = last ? "메인메뉴" : "다음";
            if (prevButton != null) prevButton.SetActive(currentPage > 0);
        }

        private void NextPage()
        {
            if (currentPage >= pages.Count - 1)
            {
                ReturnToMainMenu();
                return;
            }
            ShowPage(currentPage + 1);
        }

        private void PreviousPage()
        {
            if (currentPage > 0) ShowPage(currentPage - 1);
        }

        private void ReturnToMainMenu()
        {
            if (leaving) return;
            leaving = true;
            SceneManager.LoadScene(MainMenuSceneName);
        }

        private void Update()
        {
            InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool pressed = right.isValid &&
                           right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool value) && value;

            // 시뮬레이션에서 누른 A 가 새 씬에서도 눌린 채일 수 있어, 한 번 뗀 뒤부터 받습니다.
            if (waitingForARelease)
            {
                if (!pressed) waitingForARelease = false;
                aWasPressed = pressed;
                return;
            }

            if (pressed && !aWasPressed) NextPage();
            aWasPressed = pressed;
        }

        // ───────────── 위치 ─────────────

        private void LateUpdate()
        {
            if (window == null) return;
            Camera head = Camera.main;
            if (head == null) return;
            Transform rigRoot = head.transform.root;
            Transform t = window.transform;
            if (t.parent != rigRoot)
            {
                t.SetParent(rigRoot, false);
                t.localScale = Vector3.one * Scale;
            }

            follow.Update(rigRoot, head.transform, !placed);
            placed = true;
            Vector3 direction = follow.AnchorRotation * Vector3.forward;
            t.localPosition = follow.AnchorPosition + direction * Distance + Vector3.down * CenterDrop;
            t.localRotation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }
}
