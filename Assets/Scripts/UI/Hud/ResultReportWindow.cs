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
    /// - 자리·크기: HudWindowPlacement(기본 머리 1.4m 앞, 설정의 창 배치를 따름, 이동 막대·모서리 손잡이).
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
        // 기본 크기(2026-11-23 헤드셋: 예전 0.0013 의 130% 를 새 기본으로). 모서리로 이 기본의 70~130% 까지 조절합니다.
        private const float Scale = 0.00169f;
        private const int MaxMenuRows = 5;
        private const int MaxFailureRows = 4;
        private const string MainMenuSceneName = "MainMenu";

        private static readonly string[] PageNames = { "주문", "매출", "메뉴", "돌발상황", "기본 서비스", "종합" };
        // 기본 서비스 항목 한 줄 높이(지표 116 + 5줄 × 38 = 306 ≤ 페이지 310)
        private const float ServiceRowHeight = 38f;
        // 음식·물을 한 번 쏟을 때마다 깎는 점수
        private const float SpillPenaltyPoints = 20f;

        private HudWindow window;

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
                AttachPlacement();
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
            BuildBasicServicePage(panel, report);
            BuildSummaryPage(panel, report);
            BuildFooter(panel, pages.Count);

            AttachPlacement();
            ShowPage(0);
        }

        /// <summary>
        /// 자리·크기는 HudWindowPlacement 가 맡습니다(2026-11-23): 설정의 '창 배치'(직접 놓기/따라오기),
        /// 아래 이동 막대로 옮기기·밀고 당기기, 네 모서리로 크기 조절, 화면 다시 맞추기 때 기본 자리로.
        /// 레이가 닿는 면은 모서리 손잡이까지 잡히게 창보다 사방 48px 넓게 잡습니다.
        /// </summary>
        private void AttachPlacement()
        {
            HudWindowPlacement.Attach(window, Distance, CenterDrop, Scale);
            window.AttachInput(48f);
        }

        private void BuildOrdersPage(RectTransform panel, SimulationResultReport report)
        {
            RectTransform page = NewPage(panel, "OrdersPage");
            float rate = Rate(report.completedOrders, report.totalOrders);
            float y = AddKpi(page, "주문 점수", rate,
                report.totalOrders > 0
                    ? $"받은 주문 {report.totalOrders:N0}건 중 {report.completedOrders:N0}건 완료"
                    : "받은 주문이 없어요",
                report.totalOrders > 0 ? $"{rate:0}점" : "-");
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
            float y = AddKpi(page, "매출 점수", rate,
                $"예상 {report.expectedRevenue:N0}원 중 {report.actualRevenue:N0}원",
                report.expectedRevenue > 0 ? $"{rate:0}점" : "-");
            y = AddStats(page, y, new[]
            {
                (report.expectedGuestCount > 0 ? $"예상 매출(손님 {report.expectedGuestCount}명)" : "예상 매출",
                    $"{report.expectedRevenue:N0}원"),
                ("실제 매출", $"{report.actualRevenue:N0}원"),
                ("놓친 매출", $"{lost:N0}원")
            });
            // 예상 매출은 플레이 시간 동안 올 것으로 산정된 손님 수 × 평균 메뉴 가격입니다(2026-12-01).
            if (lost > 0)
                AddNote(page, y, "예상 매출은 플레이 시간 동안 올 손님 수 × 평균 메뉴 가격이에요. 못 받은 손님·끝내지 못한 주문만큼 빠졌어요", false);
        }

        private void BuildMenusPage(RectTransform panel, SimulationResultReport report)
        {
            RectTransform page = NewPage(panel, "MenusPage");
            float inner = Width - Pad * 2f;
            window.AddText(page, new Rect(0f, 0f, inner, 24f), "메뉴별 매출 달성률", 15f, HudTheme.Role.TextSub,
                TextAlignmentOptions.MidlineLeft);

            List<SimulationMenuResult> menus = report.menus ?? new List<SimulationMenuResult>();
            // 메뉴 점수 = 메뉴마다의 달성률 평균(종합 페이지에서도 같은 값을 씁니다)
            if (menus.Count > 0)
                window.AddText(page, new Rect(inner - 220f, 0f, 220f, 24f), $"메뉴 점수 {MenuScore(menus):0}점", 16f,
                    HudTheme.Role.Number, TextAlignmentOptions.MidlineRight, true);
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
            float y = AddKpi(page, "돌발상황 점수", rate,
                total > 0 ? $"{total:N0}번 중 {report.resolvedComplaints:N0}번 해결" : "돌발상황이 없었어요",
                total > 0 ? $"{rate:0}점" : "-");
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

        /// <summary>기본 서비스 항목 하나(점수 0~100, 해당 없으면 applies=false).</summary>
        private readonly struct ServiceItem
        {
            public readonly string label;
            public readonly bool applies;
            public readonly float score;
            public readonly string detail;

            public ServiceItem(string label, bool applies, float score, string detail)
            {
                this.label = label;
                this.applies = applies;
                this.score = Mathf.Clamp(score, 0f, 100f);
                this.detail = detail;
            }
        }

        /// <summary>
        /// 마지막 '기본 서비스' 페이지: 응대 체험 평가 요소 5가지를 각각 100점 만점으로 매기고,
        /// 해당하는 항목만 평균 내어 기본 서비스 점수로 보여 줍니다. 항목별 막대그래프로 그립니다.
        /// </summary>
        private void BuildBasicServicePage(RectTransform panel, SimulationResultReport report)
        {
            RectTransform page = NewPage(panel, "BasicServicePage");

            ServiceItem[] items = BuildServiceItems(report);
            float total = AverageScore(items, out int applied);

            float y = AddKpi(page, "기본 서비스 점수", total,
                applied > 0 ? $"{applied}개 항목 평균 · {ServiceGrade(total)}" : "평가할 응대가 없었어요",
                applied > 0 ? $"{total:0}점" : "-");
            AddScoreRows(page, y, items, 150f, 190f, ServiceRowHeight, 15f);
        }

        /// <summary>기본 서비스 5개 항목(자리 안내·물 세팅·쏟음·계산·정리)의 점수입니다.</summary>
        private static ServiceItem[] BuildServiceItems(SimulationResultReport report)
        {
            int waterTotal = report.waterOnTimeCount + report.waterLateCount;
            return new[]
            {
                new ServiceItem("대기 손님 자리 안내", report.seatingTeamCount > 0,
                    Rate(report.seatingCorrectCount, report.seatingTeamCount),
                    report.seatingTeamCount > 0
                        ? $"{report.seatingTeamCount}팀 중 {report.seatingCorrectCount}팀 알맞게"
                        : "안내할 팀 없음"),
                new ServiceItem("기본 세팅(물)", waterTotal > 0,
                    Rate(report.waterOnTimeCount, waterTotal),
                    waterTotal > 0 ? $"{waterTotal}테이블 중 {report.waterOnTimeCount}곳 제때" : "세팅할 테이블 없음"),
                new ServiceItem("나르기(쏟음)", report.totalOrders > 0 || waterTotal > 0,
                    100f - report.spillCount * SpillPenaltyPoints,
                    report.totalOrders > 0 || waterTotal > 0 ? $"음식·물 쏟음 {report.spillCount}번" : "나른 것 없음"),
                new ServiceItem("계산 응대", report.checkoutCount > 0,
                    Rate(report.checkoutPromptCount, report.checkoutCount),
                    report.checkoutCount > 0
                        ? $"{report.checkoutCount}번 중 {report.checkoutCount - report.checkoutPromptCount}번 기다리게 함"
                        : "계산 없음"),
                new ServiceItem("테이블 정리", report.clearingCount > 0,
                    Rate(report.clearingOnTimeCount, report.clearingCount),
                    report.clearingCount > 0
                        ? $"{report.clearingCount}테이블 중 {report.clearingCount - report.clearingOnTimeCount}곳 늦음"
                        : "정리할 테이블 없음")
            };
        }

        /// <summary>해당하는 항목만 평균 낸 점수입니다(하나도 없으면 0, applied=0).</summary>
        private static float AverageScore(ServiceItem[] items, out int applied)
        {
            float sum = 0f;
            applied = 0;
            foreach (ServiceItem item in items)
            {
                if (!item.applies) continue;
                sum += item.score;
                applied++;
            }
            return applied > 0 ? sum / applied : 0f;
        }

        /// <summary>항목 이름 · 막대 · 점수 · 설명 줄을 width 안에 차례로 그립니다. 다음 y 를 돌려줍니다.</summary>
        private float AddScoreRows(RectTransform page, float y, ServiceItem[] items, float labelWidth,
            float detailWidth, float rowHeight, float labelSize, float x = 0f, float width = -1f)
        {
            float inner = width > 0f ? width : Width - Pad * 2f;
            const float scoreWidth = 64f;
            float barX = x + labelWidth + 8f;
            float barWidth = inner - labelWidth - 8f - scoreWidth - detailWidth - (detailWidth > 0f ? 16f : 8f);

            foreach (ServiceItem item in items)
            {
                TextMeshProUGUI label = window.AddText(page, new Rect(x, y, labelWidth, 30f), item.label, labelSize,
                    item.applies ? HudTheme.Role.Text : HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft, true);
                OneLine(label);

                if (item.applies)
                {
                    AddBar(page, new Rect(barX, y + 10f, barWidth, 10f), item.score);
                    window.AddText(page, new Rect(barX + barWidth + 8f, y, scoreWidth, 30f), $"{item.score:0}점", 16f,
                        HudTheme.Role.Number, TextAlignmentOptions.MidlineRight, true);
                }
                else
                {
                    window.AddText(page, new Rect(barX, y, barWidth + scoreWidth + 8f, 30f), "해당 없음", 13f,
                        HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
                }

                if (detailWidth > 0f)
                {
                    TextMeshProUGUI detail = window.AddText(page,
                        new Rect(x + inner - detailWidth, y, detailWidth, 30f), item.detail, 13f,
                        HudTheme.Role.TextSub, TextAlignmentOptions.MidlineRight);
                    OneLine(detail);
                }
                y += rowHeight;
            }
            return y;
        }

        // ───────────── 마지막 '종합' 페이지 ─────────────

        private const float SummaryRowHeight = 36f;
        private const float SummaryChartWidth = 330f;

        /// <summary>영역별(주문·매출·메뉴·돌발상황·기본 서비스) 점수입니다. 종합 점수는 해당 영역 평균입니다.</summary>
        private static ServiceItem[] BuildAreaScores(SimulationResultReport report)
        {
            int incidents = report.resolvedComplaints + report.failedComplaints;
            float service = AverageScore(BuildServiceItems(report), out int serviceApplied);
            List<SimulationMenuResult> menus = report.menus ?? new List<SimulationMenuResult>();
            return new[]
            {
                new ServiceItem("주문", report.totalOrders > 0, Rate(report.completedOrders, report.totalOrders), ""),
                new ServiceItem("매출", report.expectedRevenue > 0, Rate(report.actualRevenue, report.expectedRevenue), ""),
                new ServiceItem("메뉴", menus.Count > 0, MenuScore(menus), ""),
                new ServiceItem("돌발상황", incidents > 0, Rate(report.resolvedComplaints, incidents), ""),
                new ServiceItem("기본 서비스", serviceApplied > 0, service, "")
            };
        }

        /// <summary>메뉴마다의 달성률(매출 기준, 매출이 없으면 완료 기준)을 평균 낸 점수입니다.</summary>
        private static float MenuScore(List<SimulationMenuResult> menus)
        {
            if (menus == null || menus.Count == 0) return 0f;
            float sum = 0f;
            foreach (SimulationMenuResult menu in menus) sum += MenuRate(menu);
            return sum / menus.Count;
        }

        private static float MenuRate(SimulationMenuResult menu)
        {
            return menu.expectedRevenue > 0
                ? Rate(menu.revenue, menu.expectedRevenue)
                : Rate(menu.completedCount, menu.orderCount);
        }

        /// <summary>
        /// 마지막 '종합' 페이지: 영역별 점수를 평균 낸 최종 점수, 영역 막대그래프,
        /// 그리고 칭찬 · 더 연습할 곳 · 피드백 세 줄의 시사점입니다.
        /// </summary>
        private void BuildSummaryPage(RectTransform panel, SimulationResultReport report)
        {
            RectTransform page = NewPage(panel, "SummaryPage");
            ServiceItem[] areas = BuildAreaScores(report);
            float total = AverageScore(areas, out int applied);

            float y = AddKpi(page, "최종 점수", total,
                applied > 0 ? $"{applied}개 영역 평균 · {ServiceGrade(total)}" : "평가할 기록이 없어요",
                applied > 0 ? $"{total:0}점" : "-");

            // 왼쪽: 영역별 막대그래프
            AddScoreRows(page, y, areas, 92f, 0f, SummaryRowHeight, 15f, 0f, SummaryChartWidth);

            // 오른쪽: 시사점 세 칸
            float inner = Width - Pad * 2f;
            float boxX = SummaryChartWidth + 24f;
            float boxWidth = inner - boxX;
            const float boxHeight = 60f;
            const float boxGap = 5f;

            if (applied == 0)
            {
                AddInsight(page, new Rect(boxX, y, boxWidth, boxHeight), "피드백",
                    "기록된 운영 데이터가 없어요. 손님을 받아 끝까지 운영해 보세요.", HudTheme.Role.Row, HudTheme.Role.Text);
                return;
            }

            ServiceItem best = default;
            ServiceItem worst = default;
            bool found = false;
            foreach (ServiceItem area in areas)
            {
                if (!area.applies) continue;
                if (!found || area.score > best.score) best = area;
                if (!found || area.score < worst.score) worst = area;
                found = true;
            }

            AddInsight(page, new Rect(boxX, y, boxWidth, boxHeight), $"칭찬 · {best.label} {best.score:0}점",
                PraiseFor(best.label), HudTheme.Role.GoodFill, HudTheme.Role.OnGood);
            y += boxHeight + boxGap;

            bool allGood = worst.score >= 80f;
            AddInsight(page, new Rect(boxX, y, boxWidth, boxHeight),
                allGood ? "더 연습할 곳" : $"더 연습할 곳 · {worst.label} {worst.score:0}점",
                allGood
                    ? "모든 영역이 고르게 좋아요. 손님 수를 늘려 더 바쁜 시간대에 도전해 보세요."
                    : PracticeFor(worst.label, report),
                HudTheme.Role.WarnFill, HudTheme.Role.OnWarn);
            y += boxHeight + boxGap;

            AddInsight(page, new Rect(boxX, y, boxWidth, boxHeight), "피드백", FeedbackFor(report, total),
                HudTheme.Role.Row, HudTheme.Role.Text);
        }

        private void AddInsight(RectTransform page, Rect rect, string title, string body, HudTheme.Role fill,
            HudTheme.Role ink)
        {
            Image box = window.AddImage(page, rect, fill, 12);
            window.AddText(box.rectTransform, new Rect(12f, 3f, rect.width - 24f, 20f), title, 13f, ink,
                TextAlignmentOptions.MidlineLeft, true);
            // 두 줄까지 보이게 줄바꿈을 켜고, 넘치면 말줄임합니다.
            TextMeshProUGUI text = window.AddText(box.rectTransform, new Rect(12f, 22f, rect.width - 24f, 37f), body,
                12f, ink, TextAlignmentOptions.TopLeft);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.lineSpacing = -20f;
        }

        private static string PraiseFor(string area)
        {
            switch (area)
            {
                case "주문": return "받은 주문을 끝까지 잘 챙겼어요.";
                case "매출": return "놓친 매출 없이 알뜰하게 운영했어요.";
                case "메뉴": return "메뉴마다 고르게 잘 내보냈어요.";
                case "돌발상황": return "돌발상황에 침착하게 대처했어요.";
                default: return "손님 응대 기본기가 탄탄해요.";
            }
        }

        private static string PracticeFor(string area, SimulationResultReport report)
        {
            switch (area)
            {
                case "주문": return "완성된 음식을 바로 집어 서빙하는 연습을 해 보세요.";
                case "매출": return "늦어지는 테이블부터 먼저 서빙해 실패를 줄여 보세요.";
                case "메뉴":
                {
                    SimulationMenuResult weakest = null;
                    foreach (SimulationMenuResult menu in report.menus ?? new List<SimulationMenuResult>())
                    {
                        if (weakest == null || MenuRate(menu) < MenuRate(weakest)) weakest = menu;
                    }
                    return weakest != null
                        ? $"{weakest.menuName} 주문이 자주 밀렸어요. 이 메뉴부터 챙겨 보세요."
                        : "밀리는 메뉴부터 먼저 챙겨 보세요.";
                }
                case "돌발상황": return "돌발상황 말풍선이 뜨면 제한시간 안에 먼저 확인해 주세요.";
                default:
                {
                    ServiceItem weakest = default;
                    bool found = false;
                    foreach (ServiceItem item in BuildServiceItems(report))
                    {
                        if (!item.applies) continue;
                        if (!found || item.score < weakest.score) weakest = item;
                        found = true;
                    }
                    if (!found) return "손님 응대 단계를 하나씩 끝까지 해 보세요.";
                    switch (weakest.label)
                    {
                        case "대기 손님 자리 안내": return "줄 선 손님 인원을 보고 딱 맞는 자리로 안내해 보세요.";
                        case "기본 세팅(물)": return "손님이 앉으면 물부터 바로 가져다 드리세요.";
                        case "나르기(쏟음)": return "접시는 손목을 돌리지 말고, 물 쟁반은 두 손 높이를 맞춰 옮겨 보세요.";
                        case "계산 응대": return "손님이 계산대에 오면 먼저 가서 카드를 받아 주세요.";
                        default: return "손님이 나가면 그릇을 치우고 바로 닦아 주세요.";
                    }
                }
            }
        }

        /// <summary>점수와 운영 기록에서 눈에 띄는 한 가지를 짚어 줍니다.</summary>
        private static string FeedbackFor(SimulationResultReport report, float total)
        {
            if (report.lostGuestCount > 0)
                return $"줄에서 돌아간 손님이 {report.lostGuestCount}명 있었어요. 자리가 나면 바로 안내해 회전을 높여 보세요.";
            if (report.failedComplaints > 0)
                return $"돌발상황 {report.failedComplaints}번을 놓쳐 손님이 화가 나서 나갔어요. 늦어지는 테이블을 먼저 살펴 주세요.";
            if (report.spillCount > 0)
                return $"음식이나 물을 {report.spillCount}번 쏟았어요. 서두르기보다 수평을 지키며 옮겨 보세요.";
            if (report.checkoutCount > report.checkoutPromptCount)
                return "계산을 기다린 손님이 있었어요. 식사가 끝날 즈음 계산대를 미리 살펴 주세요.";
            if (total >= 90f) return "거의 완벽한 운영이에요! 다음엔 손님 수를 늘려 도전해 보세요.";
            if (total >= 75f) return "안정적으로 운영했어요. 낮은 영역 한 곳만 보완하면 더 좋아져요.";
            return "한 번에 다 잘하기는 어려워요. 연습할 곳 한 가지부터 다시 도전해 보세요.";
        }

        private static string ServiceGrade(float score)
        {
            if (score >= 90f) return "아주 좋아요";
            if (score >= 75f) return "좋아요";
            if (score >= 60f) return "보통이에요";
            return "더 연습해 봐요";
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
        private float AddKpi(RectTransform page, string label, float rate, string detail, string valueText = null)
        {
            float inner = Width - Pad * 2f;
            window.AddText(page, new Rect(0f, 0f, inner, 22f), label, 15f, HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
            window.AddText(page, new Rect(0f, 22f, 170f, 60f), valueText ?? $"{rate:0.#}%", 46f, HudTheme.Role.Number,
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

        private void AddBar(RectTransform parent, Rect rect, float rate, HudTheme.Role fill = HudTheme.Role.Number)
        {
            int radius = Mathf.Max(1, Mathf.RoundToInt(rect.height / 2f));
            Image track = window.AddImage(parent, rect, HudTheme.Role.Line, radius);
            float width = Mathf.Max(rect.height, rect.width * Mathf.Clamp01(rate / 100f));
            window.AddImage(track.rectTransform, new Rect(0f, 0f, width, rect.height), fill, radius);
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

    }
}
