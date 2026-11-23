using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 시뮬레이션 상태 창 3개(운영 현황, 매출, 키오스크 주문)를 새 디자인으로 그립니다(2026-11-19).
    /// - 설정 창과 같은 HudWindow 모양이고, 밝게/어둡게 화면 모드를 따라갑니다. 글자는 TMP.
    /// - 몸을 따라갑니다(HudBodyFollow): 몸 앞 왼쪽에 운영 현황과 그 아래 키오스크 주문, 오른쪽에 매출.
    ///   몸을 크게 돌리거나 자리를 옮기면 천천히 다시 앞으로 옵니다. 시야를 계속 가리지 않습니다.
    /// - 창 높이는 내용(테이블 줄 수)에 맞춰 바뀝니다. 줄은 미리 만들어 두고 켜고 끄기만 합니다.
    /// - 캔버스 이름은 예전과 같아(SimulationDashboard 등) HeadLockedUiToggle(X 버튼·H 키·왼손 메뉴 제스처)로 켜고 끕니다.
    /// - 주방(전체 패스스루) 안에서는 왼쪽 자리를 주방 주문 내역판(AttachKitchenBoard)이 쓰고, 운영 현황·키오스크 주문을 숨깁니다.
    /// 값은 SimulationRunner 가 SetOperation / SetRevenue / SetKiosk 로 넣습니다.
    /// </summary>
    public sealed class StatusWindows : MonoBehaviour
    {
        public enum TableState { Ordered, Cooking, WaitingServe, Eating, Done }

        public struct TableRow
        {
            public int tableId;
            public string summary;
            public TableState state;
            public float progress;
        }

        public struct KioskRow
        {
            public int tableId;
            public string summary;
            public int price;
        }

        // 공간 배치: 머리에서 거리(m), 좌우 각도(도), 눈 높이 기준 창 위쪽 높이(m), 위아래 창 사이(m), 1픽셀 크기(m)
        private const float Distance = 1.2f;
        private const float SideAngle = 26f;
        private const float TopHeight = 0.12f;
        private const float StackGap = 0.04f;
        private const float Scale = 0.0013f;

        // 창 안 배치(픽셀)
        private const float Pad = 18f;
        private const float OperationWidth = 400f;
        private const float RevenueWidth = 260f;
        private const float KioskWidth = 380f;
        private const float RowHeight = 44f;
        private const float RowGap = 6f;
        private const float FailRowHeight = 34f;
        private const int MaxTableRows = 6;
        private const int MaxFailRows = 2;
        private const int MaxKioskRows = 5;

        private sealed class TableRowUi
        {
            public RectTransform root;
            public TextMeshProUGUI badge;
            public TextMeshProUGUI summary;
            public TextMeshProUGUI stateText;
            public Image chip;
            public TextMeshProUGUI chipText;
            public RectTransform track;
            public RectTransform fill;
        }

        private sealed class KioskRowUi
        {
            public RectTransform root;
            public TextMeshProUGUI badge;
            public TextMeshProUGUI summary;
            public TextMeshProUGUI price;
        }

        private readonly HudBodyFollow follow = new HudBodyFollow();
        private bool placed;
        private bool kitchenView;
        private bool kioskUsed;

        private HudWindow operation;
        private Image operationChip;
        private TextMeshProUGUI operationChipText;
        private readonly TextMeshProUGUI[] statValues = new TextMeshProUGUI[3];
        private readonly List<TableRowUi> tableRows = new List<TableRowUi>();
        private readonly List<RectTransform> failRows = new List<RectTransform>();
        private readonly List<TextMeshProUGUI> failTexts = new List<TextMeshProUGUI>();
        private TextMeshProUGUI operationEmpty;

        private HudWindow revenue;
        private TextMeshProUGUI revenueTotal;
        private TextMeshProUGUI revenueDishes;

        private HudWindow kiosk;
        private HudWindow kitchenBoard;
        private Image kioskChip;
        private TextMeshProUGUI kioskChipText;
        private readonly List<KioskRowUi> kioskRows = new List<KioskRowUi>();
        private TextMeshProUGUI kioskEmpty;

        private void Awake()
        {
            BuildOperation();
            BuildRevenue();
            BuildKiosk();
            kiosk.Show(false);
        }

        private void OnDestroy()
        {
            if (operation != null) Destroy(operation.gameObject);
            if (revenue != null) Destroy(revenue.gameObject);
            if (kiosk != null) Destroy(kiosk.gameObject);
        }

        // ───────────── 값 넣기 ─────────────

        public void SetOperation(int resolved, int failed, int servingFailed, bool missionFailed,
            IReadOnlyList<TableRow> rows, IReadOnlyList<string> failures)
        {
            SetText(operationChipText, missionFailed ? "미션 실패" : "정상");
            operation.SetRole(operationChip, missionFailed ? HudTheme.Role.DangerFill : HudTheme.Role.GoodFill);
            operation.SetRole(operationChipText, missionFailed ? HudTheme.Role.OnDanger : HudTheme.Role.OnGood);
            SetText(statValues[0], resolved.ToString());
            SetText(statValues[1], failed.ToString());
            SetText(statValues[2], servingFailed.ToString());

            float y = 120f;
            int shown = Mathf.Min(rows.Count, MaxTableRows);
            for (int i = 0; i < tableRows.Count; i++)
            {
                TableRowUi ui = tableRows[i];
                bool on = i < shown;
                if (ui.root.gameObject.activeSelf != on) ui.root.gameObject.SetActive(on);
                if (!on) continue;

                ui.root.anchoredPosition = new Vector2(Pad, -y);
                ApplyTableRow(ui, rows[i]);
                y += RowHeight + RowGap;
            }

            bool empty = rows.Count == 0;
            if (operationEmpty.gameObject.activeSelf != empty) operationEmpty.gameObject.SetActive(empty);
            if (empty) y += 40f;

            int failShown = Mathf.Min(failures.Count, MaxFailRows);
            int firstFail = failures.Count - failShown;
            for (int i = 0; i < failRows.Count; i++)
            {
                bool on = i < failShown;
                if (failRows[i].gameObject.activeSelf != on) failRows[i].gameObject.SetActive(on);
                if (!on) continue;

                failRows[i].anchoredPosition = new Vector2(Pad, -y);
                SetText(failTexts[i], "실패: " + failures[firstFail + i]);
                y += FailRowHeight + RowGap;
            }

            operation.SetHeight(y - RowGap + Pad);
        }

        public void SetRevenue(float total, int dishes)
        {
            SetText(revenueTotal, $"{total:N0}원");
            SetText(revenueDishes, $"{dishes:N0}개");
        }

        public void SetKiosk(IReadOnlyList<KioskRow> rows)
        {
            if (!kioskUsed)
            {
                kioskUsed = true;
                kiosk.Show(!kitchenView);
            }

            SetText(kioskChipText, rows.Count > 0 ? $"{rows.Count}건" : "대기");

            float y = 60f;
            int shown = Mathf.Min(rows.Count, MaxKioskRows);
            for (int i = 0; i < kioskRows.Count; i++)
            {
                KioskRowUi ui = kioskRows[i];
                bool on = i < shown;
                if (ui.root.gameObject.activeSelf != on) ui.root.gameObject.SetActive(on);
                if (!on) continue;

                ui.root.anchoredPosition = new Vector2(Pad, -y);
                SetText(ui.badge, $"{rows[i].tableId}번");
                SetText(ui.summary, rows[i].summary);
                SetText(ui.price, $"{rows[i].price:N0}원");
                y += RowHeight + RowGap;
            }

            bool empty = rows.Count == 0;
            if (kioskEmpty.gameObject.activeSelf != empty) kioskEmpty.gameObject.SetActive(empty);
            if (empty) y += 40f;

            kiosk.SetHeight(y - RowGap + Pad);
        }

        /// <summary>주방 주문 내역판도 같은 몸 따라가기 기준으로 놓습니다(주방 안에서 운영 현황 자리).</summary>
        public void AttachKitchenBoard(HudWindow board)
        {
            kitchenBoard = board;
        }

        /// <summary>주방(전체 패스스루) 안에서는 왼쪽 창(운영 현황·키오스크 주문)을 숨깁니다.</summary>
        public void SetKitchenView(bool inKitchen)
        {
            if (kitchenView == inKitchen) return;
            kitchenView = inKitchen;
            operation.Show(!inKitchen);
            if (kioskUsed) kiosk.Show(!inKitchen);
        }

        private void ApplyTableRow(TableRowUi ui, TableRow row)
        {
            SetText(ui.badge, $"{row.tableId}번");
            SetText(ui.summary, row.summary);

            bool cooking = row.state == TableState.Cooking;
            bool waiting = row.state == TableState.WaitingServe;

            // 조리 중이면 메뉴 아래에 진행 막대를 그리므로 메뉴 글자를 조금 올립니다.
            ui.summary.rectTransform.anchoredPosition = new Vector2(62f, cooking ? -4f : 0f);
            ui.summary.rectTransform.sizeDelta = new Vector2(ui.summary.rectTransform.sizeDelta.x, cooking ? 28f : RowHeight);
            if (ui.track.gameObject.activeSelf != cooking) ui.track.gameObject.SetActive(cooking);
            if (cooking)
            {
                float width = ui.track.sizeDelta.x * Mathf.Clamp01(row.progress);
                ui.fill.sizeDelta = new Vector2(Mathf.Max(4f, width), ui.fill.sizeDelta.y);
            }

            if (ui.chip.gameObject.activeSelf != waiting) ui.chip.gameObject.SetActive(waiting);
            if (ui.stateText.gameObject.activeSelf == waiting) ui.stateText.gameObject.SetActive(!waiting);
            if (waiting) return;

            int percent = Mathf.RoundToInt(Mathf.Clamp01(row.progress) * 100f);
            switch (row.state)
            {
                case TableState.Cooking:
                    SetText(ui.stateText, $"조리 {percent}%");
                    operation.SetRole(ui.stateText, HudTheme.Role.Number);
                    break;
                case TableState.Eating:
                    SetText(ui.stateText, "식사 중");
                    operation.SetRole(ui.stateText, HudTheme.Role.TextSub);
                    break;
                case TableState.Done:
                    SetText(ui.stateText, "완료");
                    operation.SetRole(ui.stateText, HudTheme.Role.TextSub);
                    break;
                default:
                    SetText(ui.stateText, "주문 접수");
                    operation.SetRole(ui.stateText, HudTheme.Role.TextSub);
                    break;
            }
        }

        private static void SetText(TMP_Text label, string value)
        {
            if (label.text != value) label.text = value;
        }

        // ───────────── 위치 ─────────────

        private void LateUpdate()
        {
            Camera head = Camera.main;
            if (head == null) return;
            Transform rigRoot = head.transform.root;

            follow.Update(rigRoot, head.transform, !placed);
            placed = true;

            Place(operation, rigRoot, -SideAngle, TopHeight);
            Place(revenue, rigRoot, SideAngle, TopHeight);
            float kioskTop = operation.gameObject.activeSelf
                ? TopHeight - operation.Content.sizeDelta.y * Scale - StackGap
                : TopHeight;
            Place(kiosk, rigRoot, -SideAngle, kioskTop);
            if (kitchenBoard != null && kitchenBoard.gameObject.activeSelf)
                Place(kitchenBoard, rigRoot, -SideAngle, TopHeight);
        }

        /// <summary>기준 머리 둘레(Distance)에서 좌우 angle 만큼 돌린 자리에, 위쪽이 top 높이가 되게 놓습니다.</summary>
        private void Place(HudWindow window, Transform rigRoot, float angle, float top)
        {
            Transform t = window.transform;
            if (t.parent != rigRoot)
            {
                t.SetParent(rigRoot, false);
                t.localScale = Vector3.one * Scale;
            }

            Vector3 direction = follow.AnchorRotation * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            t.localPosition = follow.AnchorPosition + direction * Distance + Vector3.up * top;
            t.localRotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        // ───────────── 창 만들기 ─────────────

        private void BuildOperation()
        {
            operation = HudWindow.Create("SimulationDashboard", new Vector2(OperationWidth, 160f), pivotTop: true);
            RectTransform panel = operation.Content;

            operation.AddText(panel, new Rect(Pad, 14f, 240f, 34f), "운영 현황", 22f, HudTheme.Role.Title,
                TextAlignmentOptions.MidlineLeft, true);
            operationChip = operation.AddImage(panel, new Rect(OperationWidth - Pad - 100f, 17f, 100f, 28f),
                HudTheme.Role.GoodFill, 14);
            operationChipText = operation.AddText(operationChip.rectTransform, new Rect(0f, 0f, 100f, 28f), "정상", 14f,
                HudTheme.Role.OnGood, TextAlignmentOptions.Center, true);

            string[] labels = { "돌발 해결", "돌발 실패", "서빙 실패" };
            float boxWidth = (OperationWidth - Pad * 2f - 12f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                Image box = operation.AddImage(panel, new Rect(Pad + i * (boxWidth + 6f), 58f, boxWidth, 54f),
                    HudTheme.Role.Row, 12);
                operation.AddText(box.rectTransform, new Rect(10f, 6f, boxWidth - 20f, 18f), labels[i], 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.TopLeft);
                statValues[i] = operation.AddText(box.rectTransform, new Rect(10f, 24f, boxWidth - 20f, 26f), "0", 20f,
                    HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft, true);
            }

            float rowWidth = OperationWidth - Pad * 2f;
            float summaryWidth = rowWidth - 62f - 104f;
            for (int i = 0; i < MaxTableRows; i++)
            {
                TableRowUi ui = new TableRowUi();
                Image row = operation.AddImage(panel, new Rect(Pad, 120f, rowWidth, RowHeight), HudTheme.Role.Row, 12);
                row.name = "TableRow";
                ui.root = row.rectTransform;

                Image badge = operation.AddImage(ui.root, new Rect(8f, 9f, 46f, 26f), HudTheme.Role.InfoFill, 8);
                ui.badge = operation.AddText(badge.rectTransform, new Rect(0f, 0f, 46f, 26f), "", 14f,
                    HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);
                ui.summary = operation.AddText(ui.root, new Rect(62f, 0f, summaryWidth, RowHeight), "", 15f,
                    HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft);
                OneLine(ui.summary);

                Image track = operation.AddImage(ui.root, new Rect(62f, 32f, summaryWidth, 4f), HudTheme.Role.Line, 2);
                ui.track = track.rectTransform;
                ui.fill = operation.AddImage(ui.track, new Rect(0f, 0f, 4f, 4f), HudTheme.Role.Number, 2).rectTransform;

                ui.stateText = operation.AddText(ui.root, new Rect(rowWidth - 104f, 0f, 96f, RowHeight), "", 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineRight);
                ui.chip = operation.AddImage(ui.root, new Rect(rowWidth - 8f - 88f, 10f, 88f, 24f),
                    HudTheme.Role.WarnFill, 12);
                ui.chipText = operation.AddText(ui.chip.rectTransform, new Rect(0f, 0f, 88f, 24f), "서빙 대기", 13f,
                    HudTheme.Role.OnWarn, TextAlignmentOptions.Center, true);

                ui.root.gameObject.SetActive(false);
                tableRows.Add(ui);
            }

            operationEmpty = operation.AddText(panel, new Rect(Pad, 120f, rowWidth, 34f), "아직 들어온 주문이 없어요", 15f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center);

            for (int i = 0; i < MaxFailRows; i++)
            {
                Image row = operation.AddImage(panel, new Rect(Pad, 120f, rowWidth, FailRowHeight),
                    HudTheme.Role.DangerFill, 10);
                row.name = "FailRow";
                TextMeshProUGUI text = operation.AddText(row.rectTransform, new Rect(10f, 0f, rowWidth - 20f, FailRowHeight),
                    "", 13f, HudTheme.Role.OnDanger, TextAlignmentOptions.MidlineLeft);
                OneLine(text);
                row.gameObject.SetActive(false);
                failRows.Add(row.rectTransform);
                failTexts.Add(text);
            }
        }

        private void BuildRevenue()
        {
            const float height = 176f;
            revenue = HudWindow.Create("RevenueDashboard", new Vector2(RevenueWidth, height), pivotTop: true);
            RectTransform panel = revenue.Content;
            float inner = RevenueWidth - Pad * 2f;

            revenue.AddText(panel, new Rect(Pad, 14f, inner, 34f), "매출", 22f, HudTheme.Role.Title,
                TextAlignmentOptions.MidlineLeft, true);
            revenue.AddText(panel, new Rect(Pad, 54f, inner, 20f), "총 매출", 13f, HudTheme.Role.TextSub,
                TextAlignmentOptions.MidlineLeft);
            // 글자 상자가 한 줄 높이보다 낮으면 말줄임 설정이 줄 전체를 숨기므로 넉넉히(30pt → 48px) 둡니다.
            revenueTotal = revenue.AddText(panel, new Rect(Pad, 72f, inner, 48f), "0원", 30f, HudTheme.Role.Number,
                TextAlignmentOptions.MidlineLeft, true);
            OneLine(revenueTotal);
            revenue.AddImage(panel, new Rect(Pad, 128f, inner, 1f), HudTheme.Role.Line, 0);
            revenue.AddText(panel, new Rect(Pad, 136f, inner, 24f), "주문 요리", 14f, HudTheme.Role.TextSub,
                TextAlignmentOptions.MidlineLeft);
            revenueDishes = revenue.AddText(panel, new Rect(Pad, 136f, inner, 24f), "0개", 16f, HudTheme.Role.Text,
                TextAlignmentOptions.MidlineRight, true);
        }

        private void BuildKiosk()
        {
            kiosk = HudWindow.Create("KioskOrderBoard", new Vector2(KioskWidth, 120f), pivotTop: true);
            RectTransform panel = kiosk.Content;
            float rowWidth = KioskWidth - Pad * 2f;

            kiosk.AddText(panel, new Rect(Pad, 14f, 240f, 34f), "키오스크 주문", 22f, HudTheme.Role.Title,
                TextAlignmentOptions.MidlineLeft, true);
            kioskChip = kiosk.AddImage(panel, new Rect(KioskWidth - Pad - 72f, 17f, 72f, 28f), HudTheme.Role.Row, 14);
            kioskChipText = kiosk.AddText(kioskChip.rectTransform, new Rect(0f, 0f, 72f, 28f), "대기", 14f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center, true);

            for (int i = 0; i < MaxKioskRows; i++)
            {
                KioskRowUi ui = new KioskRowUi();
                Image row = kiosk.AddImage(panel, new Rect(Pad, 60f, rowWidth, RowHeight), HudTheme.Role.Row, 12);
                row.name = "KioskRow";
                ui.root = row.rectTransform;
                Image badge = kiosk.AddImage(ui.root, new Rect(8f, 9f, 46f, 26f), HudTheme.Role.InfoFill, 8);
                ui.badge = kiosk.AddText(badge.rectTransform, new Rect(0f, 0f, 46f, 26f), "", 14f,
                    HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);
                ui.summary = kiosk.AddText(ui.root, new Rect(62f, 0f, rowWidth - 62f - 100f, RowHeight), "", 15f,
                    HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft);
                OneLine(ui.summary);
                ui.price = kiosk.AddText(ui.root, new Rect(rowWidth - 100f, 0f, 90f, RowHeight), "", 15f,
                    HudTheme.Role.Text, TextAlignmentOptions.MidlineRight, true);
                ui.root.gameObject.SetActive(false);
                kioskRows.Add(ui);
            }

            kioskEmpty = kiosk.AddText(panel, new Rect(Pad, 60f, rowWidth, 34f), "들어온 주문이 없어요", 15f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center);
        }

        /// <summary>한 줄로만 쓰고 넘치면 말줄임표로 줄입니다.</summary>
        private static void OneLine(TextMeshProUGUI label)
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }
    }
}
