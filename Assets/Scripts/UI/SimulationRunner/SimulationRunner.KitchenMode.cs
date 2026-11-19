using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Unity.XR.CoreUtils;

namespace Simulation
{
    /// <summary>
    /// 위저드의 조리 방식에 따른 주방 동작입니다.
    /// - 자동 조리: 주방 패스스루 창을 끄고 기존 자동 조리를 그대로 씁니다.
    /// - 매장 운영 + 직접 조리: 주방 근처에서 A 버튼(컨트롤러)으로 전체 패스스루(현실 주방)에 들어가고 나갑니다.
    /// - 직접 조리만: 처음부터 전체 패스스루로 시작하고 나가지 않습니다.
    /// 직접 조리에서는 주문이 들어와도 자동으로 조리되지 않고, 주문 내역 UI의 "음식 내보내기"를 눌러야
    /// 기존 완성 음식 프리팹이 원래 완성 음식 위치에 생성됩니다.
    /// </summary>
    public partial class SimulationRunner
    {
        private const string CookModePrefKey = "RestaurantWizard_S2_R1_Value";
        private const string CookModeAutoValue = "자동 조리";
        private const string CookModeStoreAndCookValue = "매장 운영 + 직접 조리";
        private const string CookModeCookOnlyValue = "직접 조리만";
        private const string KitchenPassthroughWindowName = "[BuildingBlock] Passthrough Window";
        private const int KitchenTicketRowCount = 4;
        private const float KitchenPressCooldown = 0.35f;
        private const float KitchenToastSeconds = 3f;

        private enum KitchenCookMode { Auto, StoreAndCook, CookOnly }

        private class SavedCameraState
        {
            public Camera camera;
            public CameraClearFlags clearFlags;
            public Color background;
            public int cullingMask;
        }

        // 이 거리(미터) 안으로 주방 카운터에 다가가면 '주방 들어가기' 버튼이 뜨고 B로 들어갈 수 있습니다.
        private const float KitchenEnterDistance = 4f;

        private KitchenCookMode cookMode = KitchenCookMode.Auto;
        private bool kitchenModeSetupDone;
        private bool inKitchenView;
        private bool kitchenButtonWasDown;
        private int kitchenUiLayer = 5;
        private float nextKitchenRayScan;
        private readonly HashSet<GameObject> kitchenRayObjects = new HashSet<GameObject>();
        private readonly HashSet<GameObject> kitchenMovedRoots = new HashSet<GameObject>();
        private float kitchenToastUntil;
        private float kitchenLastPressTime = -10f;
        private string kitchenToastMessage = string.Empty;

        private readonly List<SavedCameraState> savedKitchenCameras = new List<SavedCameraState>();
        private readonly List<KeyValuePair<Transform, int>> savedKitchenLayers =
            new List<KeyValuePair<Transform, int>>();
        private readonly List<TableOrderData> kitchenPendingOrders = new List<TableOrderData>();

        // 주방 주문 내역판·주방 들어가기 버튼(2026-11-19 새 디자인, KitchenWindows.cs)
        private KitchenOrderBoard kitchenOrderBoard;
        private KitchenPromptButton kitchenPromptButton;
        private GameObject kitchenTicketObject => kitchenOrderBoard != null ? kitchenOrderBoard.GameObject : null;
        private GameObject kitchenPromptObject => kitchenPromptButton != null ? kitchenPromptButton.GameObject : null;

        private bool IsManualCooking => cookMode != KitchenCookMode.Auto;

        private static KitchenCookMode ReadCookMode()
        {
            string value = PlayerPrefs.GetString(CookModePrefKey, CookModeAutoValue);
            if (value == CookModeStoreAndCookValue) return KitchenCookMode.StoreAndCook;
            if (value == CookModeCookOnlyValue) return KitchenCookMode.CookOnly;
            return KitchenCookMode.Auto;
        }

        /// <summary>시뮬레이션 시작 시 한 번 호출합니다. 조리 방식에 맞게 주방 환경을 준비합니다.</summary>
        private void SetupKitchenMode()
        {
            if (kitchenModeSetupDone) return;
            kitchenModeSetupDone = true;

            cookMode = ReadCookMode();

            // 주방 창문 패스스루는 모든 조리 방식에서 쓰지 않습니다. 직접 조리는 전체 패스스루를 씁니다.
            GameObject window = GameObject.Find(KitchenPassthroughWindowName);
            if (window != null) window.SetActive(false);

            if (cookMode == KitchenCookMode.Auto) return;

            EnsureKitchenTicketBoard();
            EnsureKitchenPrompt();
            StartCoroutine(KitchenModeLoop());

            if (cookMode == KitchenCookMode.CookOnly) EnterKitchenView();
        }

        /// <summary>직접 조리: 주문을 자동으로 조리하지 않고 주문 내역 UI에 올립니다.</summary>
        private void BeginManualCooking(TableOrderData order)
        {
            order.cookingStartedAt = Time.time;

            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null) continue;
                unit.cookElapsed = 0f;
                unit.isCooking = true;
                unit.isReady = false;
            }

            kitchenPendingOrders.Add(order);
            ShowKitchenToast($"{order.tableId}번 테이블 주문이 들어왔어요");
            Debug.Log($"[Kitchen] Table_{order.tableId} 주문 접수 - 직접 조리 대기");
        }

        /// <summary>"음식 내보내기": 주문의 모든 요리를 기존 완성 음식 프리팹으로 생성합니다.</summary>
        private void SendOutKitchenOrder(TableOrderData order)
        {
            if (order == null) return;

            // 직접 조리만: 계속 현실 주방에 있어서 음식을 들고 나를 수 없으므로,
            // 내보내는 즉시 손님 자리로 자동 서빙해 식사와 매출까지 이어지게 합니다.
            if (cookMode == KitchenCookMode.CookOnly)
            {
                foreach (FoodOrderUnit unit in order.units)
                {
                    if (unit == null || unit.isReady) continue;
                    unit.cookElapsed = unit.cookDuration;
                    unit.isCooking = false;
                    unit.isReady = true;
                }

                kitchenPendingOrders.Remove(order);
                ShowKitchenToast($"{order.tableId}번 테이블 음식을 내보냈어요");
                Debug.Log($"[Kitchen] Table_{order.tableId} 음식 내보내기 - 자동 서빙");
                StartCoroutine(AutoServeKitchenOrder(order));
                return;
            }

            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null || unit.isReady) continue;
                unit.cookElapsed = unit.cookDuration;
                unit.isCooking = false;
                unit.isReady = true;
                CreateReadyFoodForUnit(order, unit);
            }

            kitchenPendingOrders.Remove(order);
            ShowKitchenToast($"{order.tableId}번 테이블 음식을 내보냈어요");
            Debug.Log($"[Kitchen] Table_{order.tableId} 음식 내보내기");
        }

        /// <summary>
        /// 직접 조리만: 내보낸 음식을 손님 자리의 음식 위치에 올리고 식사를 시작합니다.
        /// 기존 ServeHeldFood 와 같은 결과(서빙 완료 → 식사 → 퇴장 시 매출)를 손 없이 만듭니다.
        /// </summary>
        private IEnumerator AutoServeKitchenOrder(TableOrderData order)
        {
            yield return new WaitForSeconds(1.2f);

            if (order == null || order.incidentFailed ||
                !tableOrders.TryGetValue(order.tableId, out TableOrderData current) || current != order)
            {
                yield break;
            }

            restaurantTables.TryGetValue(order.tableId, out RestaurantTable table);

            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null || unit.isServed) continue;

                Transform point = table != null ? table.GetFoodPoint(unit.guestSeatIndex) : null;
                if (point != null)
                {
                    GameObject prefab = GetFoodPrefab(unit.menuName);
                    GameObject served = prefab != null
                        ? Instantiate(prefab, point.position, point.rotation)
                        : CreateMenuVisual(unit.menuName);
                    if (prefab == null) served.transform.SetPositionAndRotation(point.position, point.rotation);

                    served.name = $"ServedFood_Table_{order.tableId}_Seat_{unit.guestSeatIndex}_{unit.menuName}";
                    unit.servedFoodObject = served;
                }

                unit.isServed = true;
                NotifyFoodServedForComplaint(order.tableId);
            }

            if (order.isServed) StartCoroutine(EatTableOrder(order));
        }

        private void ShowKitchenToast(string message)
        {
            kitchenToastMessage = message;
            kitchenToastUntil = Time.time + KitchenToastSeconds;
        }

        private IEnumerator KitchenModeLoop()
        {
            while (true)
            {
                if (inKitchenView && Time.time >= nextKitchenRayScan) ScanKitchenRays();

                AttachKitchenCanvases();
                HandleKitchenButton();
                UpdateKitchenPrompt();
                UpdateKitchenTickets();
                yield return null;
            }
        }

        // ───────────────────────── 입력 / 들어가기·나가기 ─────────────────────────

        private void HandleKitchenButton()
        {
            bool down = false;

            UnityEngine.XR.InputDevice rightHand =
                InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            // 2026-11-18 B → A 로 옮김(B 는 그만하기 확인 창). PC 키보드는 그대로 B 키입니다.
            bool primary = false;
            if (rightHand.isValid &&
                rightHand.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primaryButton, out primary))
            {
                down = primary;
            }

            // 같은 A 버튼을 Input System 쪽 컨트롤로도 읽습니다. 둘 중 하나만 눌림으로 잡혀도 인정합니다.
            if (!down)
            {
                ButtonControl aButton = InputSystem.FindControl(
                    "<XRController>{RightHand}/primaryButton") as ButtonControl;
                if (aButton != null && aButton.isPressed) down = true;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.bKey.isPressed) down = true;

            bool pressed = down && !kitchenButtonWasDown;
            kitchenButtonWasDown = down;
            if (pressed)
            {
                Debug.Log($"[Kitchen] A 입력 감지 - 주방 안={inKitchenView}, 주방 근처={IsNearKitchen()}");
                ToggleKitchenView();
            }
        }

        /// <summary>같은 클릭이 아주 짧은 간격으로 두 번 처리되지 않게 막습니다.</summary>
        private bool KitchenPressAllowed()
        {
            if (Time.unscaledTime - kitchenLastPressTime < KitchenPressCooldown) return false;
            kitchenLastPressTime = Time.unscaledTime;
            return true;
        }

        /// <summary>A 버튼 또는 프롬프트 버튼: 들어가기/나가기. 직접 조리만은 나갈 수 없습니다.</summary>
        private void ToggleKitchenView()
        {
            if (cookMode != KitchenCookMode.StoreAndCook) return;

            if (inKitchenView)
            {
                ExitKitchenView();
            }
            else if (IsNearKitchen())
            {
                EnterKitchenView();
            }
        }

        private bool IsNearKitchen()
        {
            Camera head = GetKitchenHeadCamera();
            if (head == null || kitchenCounter == null) return false;

            Vector3 a = head.transform.position;
            Vector3 b = kitchenCounter.transform.position;
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b) <= KitchenEnterDistance;
        }

        private void EnterKitchenView()
        {
            if (inKitchenView) return;
            inKitchenView = true;

            savedKitchenCameras.Clear();
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer < 0) uiLayer = 5;

            foreach (Camera camera in GetKitchenEyeCameras())
            {
                savedKitchenCameras.Add(new SavedCameraState
                {
                    camera = camera,
                    clearFlags = camera.clearFlags,
                    background = camera.backgroundColor,
                    cullingMask = camera.cullingMask
                });

                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.cullingMask = 1 << uiLayer;
            }

            // 현실 주방에서도 보여야 하는 패널을 UI 레이어로 옮깁니다.
            savedKitchenLayers.Clear();
            MoveToUiLayer(kitchenTicketObject, uiLayer);
            MoveToUiLayer(kitchenPromptObject, uiLayer);

            // 매출 현황과 기존 "그만하기" 버튼은 처음 주방에 들어갈 때 아직 없을 수 있어서
            // 아래 ScanKitchenRays 가 생기는 대로 옮깁니다.
            // 운영 현황(주문 처리 현황) 패널은 일부러 옮기지 않아 주방에서는 가려집니다.
            kitchenMovedRoots.Clear();

            // Meta 레이·커서도 UI 레이어로 옮겨 주방에서 보이게 합니다.
            kitchenUiLayer = uiLayer;
            kitchenRayObjects.Clear();
            ScanKitchenRays();

            Debug.Log("[Kitchen] 주방(전체 패스스루) 들어감");
        }

        private void ExitKitchenView()
        {
            if (!inKitchenView) return;
            inKitchenView = false;

            foreach (SavedCameraState state in savedKitchenCameras)
            {
                if (state.camera == null) continue;
                state.camera.clearFlags = state.clearFlags;
                state.camera.backgroundColor = state.background;
                state.camera.cullingMask = state.cullingMask;
            }
            savedKitchenCameras.Clear();

            foreach (KeyValuePair<Transform, int> pair in savedKitchenLayers)
            {
                if (pair.Key != null) pair.Key.gameObject.layer = pair.Value;
            }
            savedKitchenLayers.Clear();
            kitchenRayObjects.Clear();
            kitchenMovedRoots.Clear();

            Debug.Log("[Kitchen] 주방에서 나옴");
        }

        /// <summary>
        /// 주방 안에서 눌러야 하는 UI를 가리키는 레이 오브젝트를 UI 레이어로 옮깁니다.
        /// - Meta Interaction SDK 의 레이·커서(손, 컨트롤러)
        /// - 손끝 표시: HandPokeInteractor 가 만드는 FingertipDot
        /// 핸드 포인터 오브젝트는 다른 스크립트가 늦게 만들 수 있어 주방 안에서는 주기적으로 다시 찾습니다.
        /// </summary>
        private void ScanKitchenRays()
        {
            nextKitchenRayScan = Time.time + 0.5f;

            // 상태 창(StatusWindows)은 처음부터 UI 레이어라 옮길 필요가 없습니다.

            foreach (Transform candidate in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string candidateName = candidate.name;
                if (candidateName == "FingertipDot")
                {
                    MoveRayToUiLayer(candidate.gameObject);
                }
            }

            // Meta Interaction SDK 의 레이·커서도 UI 레이어로 옮겨 주방에서 보이게 합니다.
            kitchenIsdkRenderers.Clear();
            IsdkCanvasInput.CollectRigRenderers(kitchenIsdkRenderers);
            foreach (Renderer isdkRenderer in kitchenIsdkRenderers)
            {
                if (isdkRenderer != null) MoveRayToUiLayer(isdkRenderer.gameObject);
            }
        }

        private readonly List<Renderer> kitchenIsdkRenderers = new List<Renderer>();

        private void MoveRootToUiLayerOnce(GameObject root)
        {
            if (root == null || !kitchenMovedRoots.Add(root)) return;
            MoveToUiLayer(root, kitchenUiLayer);
        }

        private void MoveRayToUiLayer(GameObject target)
        {
            if (target == null || !kitchenRayObjects.Add(target)) return;
            savedKitchenLayers.Add(new KeyValuePair<Transform, int>(target.transform, target.layer));
            target.layer = kitchenUiLayer;
        }

        private void MoveToUiLayer(GameObject root, int layer)
        {
            if (root == null) return;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                savedKitchenLayers.Add(new KeyValuePair<Transform, int>(t, t.gameObject.layer));
                t.gameObject.layer = layer;
            }
        }

        private List<Camera> GetKitchenEyeCameras()
        {
            List<Camera> result = new List<Camera>();
            foreach (Camera camera in FindObjectsByType<Camera>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!camera.isActiveAndEnabled || camera.targetTexture != null) continue;
                if (camera.name.EndsWith("EyeAnchor") ||
                    camera.stereoTargetEye != StereoTargetEyeMask.None)
                {
                    result.Add(camera);
                }
            }

            if (result.Count == 0 && Camera.main != null) result.Add(Camera.main);
            return result;
        }

        private Camera GetKitchenHeadCamera()
        {
            XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(FindObjectsInactive.Exclude);
            return xrOrigin != null && xrOrigin.Camera != null ? xrOrigin.Camera : Camera.main;
        }

        // ───────────────────────── UI ─────────────────────────

        private void AttachKitchenCanvases()
        {
            Camera head = GetKitchenHeadCamera();
            if (head == null) return;

            // 주문 내역판은 상태 창처럼 몸을 따라갑니다(StatusWindows 가 운영 현황 자리에 놓음).
            AttachToHead(kitchenPromptObject, head, new Vector3(0f, -0.34f, 1.0f), 0.0009f);

            // XRI 레이가 이 캔버스를 인식하려면 이벤트 카메라가 필요합니다. 비어 있으면 머리 카메라를 지정합니다.
            AssignKitchenEventCamera(kitchenPromptObject, head);
        }

        private static void AssignKitchenEventCamera(GameObject canvasObject, Camera head)
        {
            if (canvasObject == null) return;

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null) canvas.worldCamera = head;
        }

        private static void AttachToHead(GameObject canvasObject, Camera head, Vector3 localPosition, float scale)
        {
            if (canvasObject == null) return;

            Transform t = canvasObject.transform;
            if (t.parent != head.transform) t.SetParent(head.transform, false);
            t.localPosition = localPosition;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * scale;
        }

        private void UpdateKitchenPrompt()
        {
            if (kitchenPromptObject == null) return;

            bool show;
            if (cookMode == KitchenCookMode.CookOnly) show = false;
            else if (inKitchenView) show = true;
            else show = IsNearKitchen();

            kitchenPromptButton.SetActive(show);
            if (!show) return;
            if (inKitchenView) kitchenPromptButton.Set("주방에서 나가기", 0);
            else kitchenPromptButton.Set("주방 들어가기", kitchenPendingOrders.Count);
        }

        private void UpdateKitchenTickets()
        {
            if (kitchenOrderBoard == null) return;

            // 식당 화면의 다른 패널과 겹치지 않도록 주방 안에서만 보여 줍니다.
            kitchenOrderBoard.SetActive(inKitchenView);

            // 손님이 떠나 사라진 주문은 목록에서 뺍니다.
            kitchenPendingOrders.RemoveAll(order =>
                order == null || order.isFinished ||
                !tableOrders.TryGetValue(order.tableId, out TableOrderData current) ||
                current != order);

            kitchenOrderBoard.SetCount(kitchenPendingOrders.Count);
            int shown = Mathf.Min(kitchenPendingOrders.Count, KitchenTicketRowCount);
            for (int i = 0; i < shown; i++)
            {
                TableOrderData order = kitchenPendingOrders[i];
                // 일반 손님이 퇴장하는 시점까지의 남은 시간입니다. 기존 규칙과 같게
                // 조리시간 + 유예 + 위저드 제한시간 + 일반 손님 추가 대기로 계산합니다.
                // (제한시간 하나만 쓰면 "불만 뒤 기다려 주는 시간"이라 훨씬 짧게 나옵니다.)
                float limit = order.cookDuration + DelayGraceSeconds +
                    GetConfiguredComplaintTimeLimit(order) + GeneralExitExtraSeconds;
                float remaining = Mathf.Max(0f, limit - (Time.time - order.cookingStartedAt));
                int minutes = Mathf.FloorToInt(remaining / 60f);
                int seconds = Mathf.FloorToInt(remaining % 60f);
                float fraction = remaining / Mathf.Max(1f, limit);

                // 남은 시간이 20% 아래로 줄면 줄이 빨개집니다(예전에는 40%부터 서서히 붉어짐).
                kitchenOrderBoard.SetRow(i, order.tableId, BuildKitchenOrderLine(order),
                    $"{minutes:00}:{seconds:00}", fraction, fraction < 0.2f);
            }

            kitchenOrderBoard.SetToast(Time.time < kitchenToastUntil ? kitchenToastMessage : null);
        }

        /// <summary>
        /// 주문 한 줄 요약입니다. 메뉴 이름이 길어도 줄 밖으로 넘치지 않게 이름을 줄이고, 종류가 많으면 "외 N종"으로 묶습니다.
        /// 예: "국밥 1 · 라면 4 · 외 1종"
        /// </summary>
        private static string BuildKitchenOrderLine(TableOrderData order)
        {
            const int MaxNameLength = 6;
            const int MaxShownMenus = 2;

            List<string> names = new List<string>();
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null || string.IsNullOrWhiteSpace(unit.menuName)) continue;
                if (!counts.ContainsKey(unit.menuName))
                {
                    counts[unit.menuName] = 0;
                    names.Add(unit.menuName);
                }
                counts[unit.menuName]++;
            }

            StringBuilder line = new StringBuilder();
            for (int i = 0; i < names.Count && i < MaxShownMenus; i++)
            {
                string name = names[i];
                if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength) + "…";
                if (i > 0) line.Append(" · ");
                line.Append($"{name} {counts[names[i]]}");
            }

            if (names.Count > MaxShownMenus) line.Append($" · 외 {names.Count - MaxShownMenus}종");
            return line.ToString();
        }

        private void EnsureKitchenTicketBoard()
        {
            if (kitchenOrderBoard != null) return;

            kitchenOrderBoard = new KitchenOrderBoard(KitchenTicketRowCount, rowIndex =>
            {
                if (!KitchenPressAllowed()) return;
                if (rowIndex < kitchenPendingOrders.Count) SendOutKitchenOrder(kitchenPendingOrders[rowIndex]);
            });
            kitchenOrderBoard.SetActive(false);
            EnsureStatusWindows();
            statusWindows.AttachKitchenBoard(kitchenOrderBoard.Window);
        }

        private void EnsureKitchenPrompt()
        {
            if (kitchenPromptButton != null) return;

            kitchenPromptButton = new KitchenPromptButton(() =>
            {
                if (KitchenPressAllowed()) ToggleKitchenView();
            });
            kitchenPromptButton.SetActive(false);
        }
    }
}
