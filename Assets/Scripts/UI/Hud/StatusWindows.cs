using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 시뮬레이션 상태 창 2개(운영 현황, 매출)를 새 디자인으로 그립니다(2026-11-19).
    /// - 설정 창과 같은 HudWindow 모양이고, 밝게/어둡게 화면 모드를 따라갑니다. 글자는 TMP.
    /// - 기본 자리: 몸 앞 왼쪽에 운영 현황, 오른쪽에 매출.
    /// - 결과 보고서 창처럼 이동 막대로 옮기고 모서리로 키울 수 있고, 설정의 '창 배치'(직접 놓기 / 따라오기)를 따릅니다
    ///   (HudWindowPlacement, 2026-11-28). 화면 다시 맞추기를 하면 기본 자리·크기로 돌아옵니다.
    /// - 운영 현황 테이블 줄마다 주문 가격을 보여 줍니다(2026-11-29). 예전 키오스크 주문 창(테이블·메뉴·가격)은
    ///   운영 현황과 겹치는 정보라 없애고 가격만 운영 현황으로 옮겼습니다. 주문 방식(키오스크/직접 받기)과 상관없이 같습니다.
    /// - 옮기거나 키울 때 다른 창에 닿으면 멈춥니다. 이미 놓인 창을 밀어내지는 않습니다(2026-11-29).
    /// - 창 높이는 내용(테이블 줄 수)에 맞춰 바뀝니다. 줄은 미리 만들어 두고 켜고 끄기만 합니다.
    /// - 캔버스 이름은 예전과 같아(SimulationDashboard 등) HeadLockedUiToggle(X 버튼·H 키·왼손 메뉴 제스처)로 켜고 끕니다.
    /// - 주방(전체 패스스루) 안에서는 주방 주문 내역판(AttachKitchenBoard)이 더해지고 운영 현황·매출도 보입니다(2026-11-29).
    ///   주방 기본 배치: 왼쪽에 주문 내역판, 오른쪽에 운영 현황과 그 바로 아래 매출. 창 자리는 식당과 주방을 따로 기억합니다.
    /// 값은 SimulationRunner 가 SetOperation / SetRevenue 로 넣습니다.
    /// </summary>
    // 창 자리(HudWindowPlacement.LateUpdate)가 정해진 뒤에 주문 내역판을 운영 현황 아래로 맞추도록 늦게 돕니다.
    [DefaultExecutionOrder(100)]
    public sealed class StatusWindows : MonoBehaviour
    {
        public enum TableState { Ordered, Cooking, WaitingServe, Eating, Done }

        public struct TableRow
        {
            public int tableId;
            public string summary;
            public TableState state;
            public float progress;
            /// <summary>주문 금액(원). 0 이하면 가격 줄을 비웁니다.</summary>
            public int price;
        }

        // 공간 배치: 머리에서 거리(m), 좌우 각도(도), 눈 높이 기준 창 위쪽 높이(m), 위아래 창 사이(m), 1픽셀 크기(m)
        private const float Distance = 1.2f;
        private const float SideAngle = 26f;
        private const float TopHeight = 0.12f;
        private const float Scale = 0.0013f;

        // 창 안 배치(픽셀). 테이블 줄은 메뉴 아래에 가격(과 조리 중이면 진행 막대)을 한 줄 더 그려 조금 높습니다.
        private const float Pad = 18f;
        private const float OperationWidth = 400f;
        // 매출 창은 운영 현황과 같은 폭(2026-11-29): 주방에서 위아래로 붙일 때 가장자리가 맞게.
        private const float RevenueWidth = OperationWidth;
        private const float RowHeight = 52f;
        private const float PriceWidth = 92f;
        private const float RowGap = 6f;
        private const float FailRowHeight = 34f;
        private const int MaxTableRows = 6;
        private const int MaxFailRows = 2;

        private sealed class TableRowUi
        {
            public RectTransform root;
            public TextMeshProUGUI badge;
            public TextMeshProUGUI summary;
            public TextMeshProUGUI price;
            public TextMeshProUGUI stateText;
            public Image chip;
            public TextMeshProUGUI chipText;
            public RectTransform track;
            public RectTransform fill;
        }

        // 창마다 자리·크기 담당(이동 막대로 옮기기, 모서리로 크기, 설정의 직접 놓기/따라오기, 2026-11-28)
        private HudWindowPlacement operationPlace;
        private HudWindowPlacement revenuePlace;
        private HudWindowPlacement kitchenBoardPlace;
        private bool kitchenView;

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

        private HudWindow kitchenBoard;

        private void Awake()
        {
            BuildOperation();
            BuildRevenue();

            // 결과 보고서 창과 같은 방식으로 옮기고 키울 수 있게 합니다. 기본 자리는 예전과 같습니다:
            // 머리 둘레 1.2m, 왼쪽 26도에 운영 현황, 오른쪽 26도에 매출, 창 위쪽이 눈보다 12cm 위.
            operationPlace = Attach(operation, SideOffset(-SideAngle, TopHeight));
            revenuePlace = Attach(revenue, SideOffset(SideAngle, TopHeight));

            // 주방(패스스루) 안 기본 배치(2026-11-29): 왼쪽에 주문 내역판(내보내기 버튼이 있어 따로),
            // 오른쪽에 운영 현황 + 바로 아래 매출 묶음(이동 막대 하나, StackRevenue).
            operationPlace.SetKitchenDefaultOffset(SideOffset(SideAngle, TopHeight));
            CollectStackHandles();
        }

        // ───────────── 주방: 운영 현황 + 매출 묶음(2026-11-29) ─────────────
        // 주방에서는 매출 창이 운영 현황 창 바로 아래(4cm)에 붙어 다니고, 이동 막대·아래 모서리 손잡이는 묶음 맨 아래(매출 창)에
        // 하나씩만 둡니다. 그 손잡이는 운영 현황 창의 자리 담당(operationPlace)을 움직여 두 창이 같이 옮겨지고 같이 커집니다.
        // 운영 현황이 길어지면 매출 창이 따라 내려가 겹치지 않습니다. 식당에서는 두 창이 좌우로 떨어져 각자 움직입니다.
        private const float StackGap = 0.04f;
        private GameObject operationBar;
        private GameObject operationBarHit;
        private readonly GameObject[] operationBottomCorners = new GameObject[2];
        private HudWindowHandle revenueBarHandle;
        private readonly GameObject[] revenueTopCorners = new GameObject[2];
        private readonly HudWindowHandle[] revenueBottomHandles = new HudWindowHandle[2];
        private bool stacked;

        private void CollectStackHandles()
        {
            operationBar = operation.MoveBar.gameObject;
            operationBarHit = FindChild(operation.MoveBar.transform.parent, "MoveBarHit");
            Transform revenueHit = revenue.MoveBar.transform.parent.Find("MoveBarHit");
            revenueBarHandle = revenueHit != null ? revenueHit.GetComponent<HudWindowHandle>() : null;
            for (int i = 0; i < 2; i++)
            {
                operationBottomCorners[i] = FindChild(operation.transform, "CornerHandle" + (i + 2));
                revenueTopCorners[i] = FindChild(revenue.transform, "CornerHandle" + i);
                GameObject bottom = FindChild(revenue.transform, "CornerHandle" + (i + 2));
                revenueBottomHandles[i] = bottom != null ? bottom.GetComponent<HudWindowHandle>() : null;
            }
        }

        private static GameObject FindChild(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            return child != null ? child.gameObject : null;
        }

        /// <summary>주방에 들어가면 묶고, 나오면 풉니다. 묶는 동안 매출 창 자리 담당은 쉬고(식당 자리는 따로 기억됨), 손잡이는 운영 현황을 움직입니다.</summary>
        private void SetStacked(bool on)
        {
            if (stacked == on) return;
            stacked = on;
            revenuePlace.enabled = !on;
            HudWindowPlacement target = on ? operationPlace : revenuePlace;
            if (revenueBarHandle != null) revenueBarHandle.SetPlacement(target);
            foreach (HudWindowHandle handle in revenueBottomHandles)
                if (handle != null) handle.SetPlacement(target);
            foreach (GameObject corner in revenueTopCorners) SetActive(corner, !on);
            SetActive(operationBar, !on);
            SetActive(operationBarHit, !on);
            foreach (GameObject corner in operationBottomCorners) SetActive(corner, !on);
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active) target.SetActive(active);
        }

        /// <summary>매출 창을 운영 현황 창 바로 아래(같은 방향·크기, 4cm 틈)에 붙입니다.</summary>
        private void StackRevenue()
        {
            if (!stacked) return;
            Transform top = operation.transform;
            Transform below = revenue.transform;
            if (below.parent != top.parent) below.SetParent(top.parent, false);
            below.localScale = top.localScale;
            below.rotation = top.rotation;
            below.position = top.position - top.up * (operation.Content.sizeDelta.y * top.lossyScale.y + StackGap);
        }

        private HudWindowPlacement Attach(HudWindow window, Vector3 defaultOffset)
        {
            HudWindowPlacement placement = HudWindowPlacement.Attach(window, defaultOffset, Scale);
            placement.OverlapCheck = OverlapMask;
            // 모서리 손잡이는 창 밖에 있어 레이가 닿는 면을 넓힙니다(결과 보고서 창과 같음).
            window.AttachInput(48f);
            return placement;
        }

        /// <summary>머리 둘레(Distance)에서 좌우 angle 만큼 돌린 자리, 창 위쪽이 top 높이(기준 머리에서 본 offset).</summary>
        private static Vector3 SideOffset(float angle, float top)
        {
            return Quaternion.Euler(0f, angle, 0f) * Vector3.forward * Distance + Vector3.up * top;
        }

        private void OnDestroy()
        {
            if (operation != null) Destroy(operation.gameObject);
            if (revenue != null) Destroy(revenue.gameObject);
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

        /// <summary>주방 주문 내역판도 상태 창과 같은 방식으로 놓습니다(기본 자리: 주방 안 왼쪽, 예전 운영 현황 자리).</summary>
        public void AttachKitchenBoard(HudWindow board)
        {
            kitchenBoard = board;
            if (board == null || board.GetComponent<HudWindowPlacement>() != null) return;
            // 주방 주문 내역판도 옮기고 키울 수 있습니다. 내보내기 버튼을 누르는 창이라 왼쪽에 따로 둡니다.
            // (내역판은 KitchenWindows 가 이미 입력을 붙였으므로 자리 담당만 붙입니다.)
            kitchenBoardPlace = HudWindowPlacement.Attach(board, SideOffset(-SideAngle, TopHeight), Scale);
            kitchenBoardPlace.OverlapCheck = OverlapMask;
        }

        /// <summary>주방에서는 매출 창을 운영 현황 창 아래에 붙입니다(운영 현황 높이가 내용에 따라 바뀜).</summary>
        private void LateUpdate()
        {
            StackRevenue();
        }

        /// <summary>
        /// 주방(전체 패스스루)에 들어가고 나올 때 부릅니다. 운영 현황·매출 창은 주방에서도 그대로 보이고(2026-11-29,
        /// 주방장 시점에서도 불만·서빙 실패·테이블 상태를 알 수 있게), 창 자리는 식당·주방 따로 기억합니다.
        /// 주방에서는 운영 현황 + 매출을 한 묶음으로 붙입니다.
        /// </summary>
        public void SetKitchenView(bool inKitchen)
        {
            if (kitchenView == inKitchen) return;
            kitchenView = inKitchen;
            // 각 창 HudWindowPlacement 가 자리를 바꿔 넣은 뒤 묶음을 켜고 끕니다.
            HudPlacement.SetKitchen(inKitchen);
            SetStacked(inKitchen);
        }

        private void ApplyTableRow(TableRowUi ui, TableRow row)
        {
            SetText(ui.badge, $"{row.tableId}번");
            SetText(ui.summary, row.summary);
            SetText(ui.price, row.price > 0 ? $"{row.price:N0}원" : "");

            bool cooking = row.state == TableState.Cooking;
            bool waiting = row.state == TableState.WaitingServe;

            // 조리 중이면 가격 옆(메뉴 아래 줄)에 진행 막대를 그립니다.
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

        // ───────────── 창끼리 겹치지 않게 ─────────────

        // 창 사이에 둘 최소 틈(도). 머리에서 본 각도로 잽니다.
        private const float ApartGapDegrees = 1.5f;

        // 겹침 검사에 쓰는 배열은 한 번만 만들어 재사용합니다.
        private readonly HudWindow[] apartWindows = new HudWindow[3];
        private readonly HudWindowPlacement[] apartPlaces = new HudWindowPlacement[3];
        private static readonly Vector3[] boxCorners = new Vector3[4];

        private struct AngleBox
        {
            public float yawMin, yawMax, pitchMin, pitchMax;
        }

        /// <summary>
        /// 창을 옮기거나 키울 때 다른 상태 창과 겹치지 않게 막습니다(2026-11-29). 이미 놓인 창은 밀어내지 않고,
        /// 잡고 있는 창이 다른 창에 닿으면 거기서 멈춥니다(HudWindowPlacement 가 이 검사로 그 프레임 움직임을 되돌림).
        /// 머리에서 본 좌우·위아래 각도 범위로 겹침을 봅니다. 돌려주는 값: 겹치는 창 번호의 비트(운영 현황 0, 매출 1, 주방 내역판 2).
        /// 주방에서 묶여 있으면 운영 현황 + 매출을 한 덩어리(0)로 봅니다.
        /// </summary>
        private int OverlapMask(HudWindowPlacement self)
        {
            Camera head = Camera.main;
            if (head == null) return 0;
            Vector3 eye = head.transform.position;
            float headYaw = head.transform.eulerAngles.y;
            // 운영 현황이 이번 프레임에 움직였을 수 있어 매출 창을 먼저 그 아래로 다시 붙인 뒤 잽니다.
            StackRevenue();

            // 매 프레임 새 배열을 만들지 않도록(안드로이드 GC 끊김 방지) 미리 만든 배열에 채워 씁니다.
            HudWindow[] windows = apartWindows;
            HudWindowPlacement[] places = apartPlaces;
            windows[0] = operation; windows[1] = revenue; windows[2] = kitchenBoard;
            places[0] = operationPlace; places[1] = revenuePlace; places[2] = kitchenBoardPlace;

            int selfIndex = -1;
            for (int i = 0; i < places.Length; i++)
                if (places[i] == self) selfIndex = i;
            if (selfIndex < 0 || !Visible(windows[selfIndex], places[selfIndex])) return 0;

            AngleBox mine = BoxOf(selfIndex, eye, headYaw);
            int mask = 0;
            for (int i = 0; i < windows.Length; i++)
            {
                if (i == selfIndex || !Visible(windows[i], places[i])) continue;
                // 묶여 있으면 매출 창은 운영 현황 덩어리에 들어 있어 따로 보지 않습니다.
                if (stacked && i == 1) continue;
                if (Overlap(mine, BoxOf(i, eye, headYaw))) mask |= 1 << i;
            }
            return mask;
        }

        /// <summary>창 하나의 각도 범위. 묶여 있으면 운영 현황(0)에 매출 창까지 합칩니다.</summary>
        private AngleBox BoxOf(int index, Vector3 eye, float headYaw)
        {
            AngleBox box = Box(apartWindows[index], eye, headYaw);
            if (index != 0 || !stacked || !revenue.gameObject.activeInHierarchy) return box;
            AngleBox below = Box(revenue, eye, headYaw);
            box.yawMin = Mathf.Min(box.yawMin, below.yawMin);
            box.yawMax = Mathf.Max(box.yawMax, below.yawMax);
            box.pitchMin = Mathf.Min(box.pitchMin, below.pitchMin);
            box.pitchMax = Mathf.Max(box.pitchMax, below.pitchMax);
            return box;
        }

        private static bool Visible(HudWindow window, HudWindowPlacement place)
        {
            return window != null && place != null && window.gameObject.activeInHierarchy;
        }

        private static AngleBox Box(HudWindow window, Vector3 eye, float headYaw)
        {
            Vector3[] corners = boxCorners;
            window.Content.GetWorldCorners(corners);
            var box = new AngleBox { yawMin = 999f, yawMax = -999f, pitchMin = 999f, pitchMax = -999f };
            foreach (Vector3 corner in corners)
            {
                Vector3 d = corner - eye;
                float yaw = Mathf.DeltaAngle(headYaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                float pitch = Mathf.Asin(Mathf.Clamp(d.y / Mathf.Max(d.magnitude, 0.0001f), -1f, 1f)) * Mathf.Rad2Deg;
                box.yawMin = Mathf.Min(box.yawMin, yaw);
                box.yawMax = Mathf.Max(box.yawMax, yaw);
                box.pitchMin = Mathf.Min(box.pitchMin, pitch);
                box.pitchMax = Mathf.Max(box.pitchMax, pitch);
            }
            return box;
        }

        private static bool Overlap(AngleBox a, AngleBox b)
        {
            return a.yawMin < b.yawMax + ApartGapDegrees && b.yawMin < a.yawMax + ApartGapDegrees &&
                   a.pitchMin < b.pitchMax + ApartGapDegrees && b.pitchMin < a.pitchMax + ApartGapDegrees;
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

                Image badge = operation.AddImage(ui.root, new Rect(8f, (RowHeight - 26f) * 0.5f, 46f, 26f), HudTheme.Role.InfoFill, 8);
                ui.badge = operation.AddText(badge.rectTransform, new Rect(0f, 0f, 46f, 26f), "", 14f,
                    HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);
                // 위 줄: 메뉴, 아래 줄: 주문 가격(과 조리 중이면 그 옆 진행 막대)
                ui.summary = operation.AddText(ui.root, new Rect(62f, 5f, summaryWidth, 24f), "", 15f,
                    HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft);
                OneLine(ui.summary);
                ui.price = operation.AddText(ui.root, new Rect(62f, 29f, PriceWidth, 18f), "", 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
                OneLine(ui.price);

                Image track = operation.AddImage(ui.root, new Rect(62f + PriceWidth + 4f, 36f, summaryWidth - PriceWidth - 4f, 4f),
                    HudTheme.Role.Line, 2);
                ui.track = track.rectTransform;
                ui.fill = operation.AddImage(ui.track, new Rect(0f, 0f, 4f, 4f), HudTheme.Role.Number, 2).rectTransform;

                ui.stateText = operation.AddText(ui.root, new Rect(rowWidth - 104f, 0f, 96f, RowHeight), "", 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineRight);
                ui.chip = operation.AddImage(ui.root, new Rect(rowWidth - 8f - 88f, (RowHeight - 24f) * 0.5f, 88f, 24f),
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

        /// <summary>한 줄로만 쓰고 넘치면 말줄임표로 줄입니다.</summary>
        private static void OneLine(TextMeshProUGUI label)
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }
    }
}
