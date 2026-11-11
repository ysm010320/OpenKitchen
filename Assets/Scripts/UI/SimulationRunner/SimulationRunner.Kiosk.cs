using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Unity.XR.CoreUtils;

namespace Simulation
{
    /// <summary>
    /// 위저드의 주문 방식이 "키오스크"일 때의 주문 흐름입니다.
    /// 손님이 앉고 잠시 뒤 테이블 키오스크에서 자동으로 주문하며, 직원 대화 없이
    /// 주문 현황 UI(테이블, 음식, 가격)만 표시합니다. "직접 받기"일 때는 아무것도 바꾸지 않습니다.
    /// </summary>
    public partial class SimulationRunner
    {
        private const string OrderModePrefKey = "RestaurantWizard_S1_R0_Value";
        private const string KioskOrderModeValue = "키오스크";

        [Header("키오스크 주문")]
        [SerializeField, Tooltip("손님이 앉은 뒤 키오스크로 주문하기까지 걸리는 최소 시간(초)입니다.")]
        private float kioskOrderDelayMin = 5f;

        [SerializeField, Tooltip("손님이 앉은 뒤 키오스크로 주문하기까지 걸리는 최대 시간(초)입니다.")]
        private float kioskOrderDelayMax = 8f;

        private GameObject kioskBoardObject;
        private Text kioskBoardBody;
        private bool kioskSetupDone;

        // "직접 조리만"은 시작부터 끝까지 전체 패스스루라 주문 말풍선을 볼 수도 누를 수도 없습니다.
        // 그래서 주문 방식 설정과 상관없이 자동 주문으로 처리합니다.
        private bool IsKioskOrderMode =>
            PlayerPrefs.GetString(OrderModePrefKey, string.Empty) == KioskOrderModeValue ||
            ReadCookMode() == KitchenCookMode.CookOnly;

        /// <summary>키오스크 모드면 모든 테이블에 키오스크를 놓고 주문 현황 UI를 시작합니다.</summary>
        private void SetupKiosks()
        {
            if (kioskSetupDone || !IsKioskOrderMode) return;
            kioskSetupDone = true;

            foreach (RestaurantTable table in restaurantTables.Values)
            {
                if (table != null) table.ShowKiosk();
            }

            EnsureKioskBoard();
            StartCoroutine(KioskBoardLoop());
        }

        /// <summary>착석한 테이블의 주문을 시작합니다. 키오스크면 자동 주문, 아니면 주문 말풍선을 띄웁니다.</summary>
        private void RequestTableOrder(RestaurantTable table)
        {
            if (table == null) return;

            if (IsKioskOrderMode)
            {
                SetupKiosks();
                StartCoroutine(KioskAutoOrder(table));
                return;
            }

            table.ShowOrderButton(GetKoreanUIFont());
        }

        private IEnumerator KioskAutoOrder(RestaurantTable table)
        {
            float min = Mathf.Max(0f, kioskOrderDelayMin);
            float max = Mathf.Max(min, kioskOrderDelayMax);
            yield return new WaitForSeconds(Random.Range(min, max));

            if (table != null) table.AutoRequestOrder();
        }

        private IEnumerator KioskBoardLoop()
        {
            while (true)
            {
                UpdateKioskBoard();
                yield return new WaitForSeconds(0.25f);
            }
        }

        private void UpdateKioskBoard()
        {
            EnsureKioskBoard();
            if (kioskBoardBody == null) return;

            List<int> tableIds = new List<int>(tableOrders.Keys);
            tableIds.Sort();

            StringBuilder builder = new StringBuilder();
            foreach (int tableId in tableIds)
            {
                TableOrderData order = tableOrders[tableId];
                if (order == null || order.isFinished) continue;

                int total = 0;
                foreach (FoodOrderUnit unit in order.units)
                {
                    if (unit != null) total += unit.acceptedPrice;
                }

                builder.AppendLine(
                    $"{order.tableId}번  {order.BuildSummary(true)}  {total:N0}원");
            }

            kioskBoardBody.text = builder.Length > 0
                ? builder.ToString()
                : "주문 대기 중...";
        }

        private void EnsureKioskBoard()
        {
            if (kioskBoardObject != null)
            {
                AttachKioskBoardToVrCamera();
                return;
            }

            kioskBoardObject = new GameObject("KioskOrderBoard");
            Canvas canvas = kioskBoardObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 500;
            kioskBoardObject.AddComponent<CanvasScaler>();
            kioskBoardObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform canvasRect = kioskBoardObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(430f, 330f);
            AttachKioskBoardToVrCamera();

            GameObject panel = new GameObject("Panel");
            panel.transform.SetParent(kioskBoardObject.transform, false);
            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(20f, -20f);
            panelRect.sizeDelta = new Vector2(430f, 330f);
            Image background = panel.AddComponent<Image>();
            background.raycastTarget = false;
            StyleHudCard(background, HudSurface);
            CreateHudHeader(panel.transform, 0.82f, HudBlue);

            GameObject titleObject = new GameObject("Title");
            titleObject.transform.SetParent(panel.transform, false);
            RectTransform titleRect = titleObject.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.04f, 0.82f);
            titleRect.anchorMax = new Vector2(0.96f, 0.97f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            Text title = titleObject.AddComponent<Text>();
            title.font = GetKoreanUIFont();
            title.text = "키오스크 주문 현황";
            title.fontSize = 30;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleLeft;
            title.color = Color.white;
            title.raycastTarget = false;

            GameObject bodyObject = new GameObject("Body");
            bodyObject.transform.SetParent(panel.transform, false);
            RectTransform bodyRect = bodyObject.AddComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0.04f, 0.05f);
            bodyRect.anchorMax = new Vector2(0.96f, 0.81f);
            bodyRect.offsetMin = Vector2.zero;
            bodyRect.offsetMax = Vector2.zero;
            kioskBoardBody = bodyObject.AddComponent<Text>();
            kioskBoardBody.font = GetKoreanUIFont();
            kioskBoardBody.fontSize = 22;
            kioskBoardBody.color = HudInkSub;
            kioskBoardBody.alignment = TextAnchor.UpperLeft;
            kioskBoardBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            kioskBoardBody.verticalOverflow = VerticalWrapMode.Overflow;
            kioskBoardBody.raycastTarget = false;
        }

        /// <summary>주문 현황을 HMD 시야 왼쪽에 고정합니다. 매출 현황은 오른쪽에 있습니다.</summary>
        private void AttachKioskBoardToVrCamera()
        {
            if (kioskBoardObject == null) return;

            XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(FindObjectsInactive.Exclude);
            Camera vrCamera = xrOrigin != null && xrOrigin.Camera != null
                ? xrOrigin.Camera
                : Camera.main;
            if (vrCamera == null) return;

            RectTransform boardRect = kioskBoardObject.GetComponent<RectTransform>();
            if (boardRect.parent != vrCamera.transform)
            {
                boardRect.SetParent(vrCamera.transform, false);
            }

            // 운영 현황 패널(왼쪽 위, 같은 자리)과 겹치지 않도록 그 아래에 둡니다.
            boardRect.localPosition = new Vector3(-0.48f - KitchenEdgeOffset(), -0.52f, 1.25f);
            boardRect.localRotation = Quaternion.identity;
            boardRect.localScale = Vector3.one * 0.0011f;
        }
    }
}
