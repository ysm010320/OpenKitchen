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
    /// - 매장 운영 + 직접 조리: 주방 근처에서 B 버튼으로 전체 패스스루(현실 주방)에 들어가고 나갑니다.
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
        // 주방(전체 패스스루) 안에서는 가운데 시야를 비우려고 좌우 패널을 이만큼(m) 더 바깥으로 보냅니다.
        public const float HudEdgeShift = 0.18f;
        private const float KitchenEdgeShift = HudEdgeShift;
        private const float KitchenRayMaxDistance = 8f;
        private const float KitchenToastSeconds = 3f;

        private enum KitchenCookMode { Auto, StoreAndCook, CookOnly }

        private class SavedCameraState
        {
            public Camera camera;
            public CameraClearFlags clearFlags;
            public Color background;
            public int cullingMask;
        }

        private class KitchenTicketRow
        {
            public GameObject root;
            public Text label;
            public Button button;
            public Image background;
            public Image accent;
        }

        // 이 거리(미터) 안으로 주방 카운터에 다가가면 '주방 들어가기' 버튼이 뜨고 B로 들어갈 수 있습니다.
        private const float KitchenEnterDistance = 4f;

        private KitchenCookMode cookMode = KitchenCookMode.Auto;
        private bool kitchenModeSetupDone;
        private bool inKitchenView;
        private bool kitchenButtonWasDown;
        private bool kitchenLeftTriggerWasDown;
        private bool kitchenRightTriggerWasDown;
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
        private readonly List<KitchenTicketRow> kitchenTicketRows = new List<KitchenTicketRow>();

        private GameObject kitchenTicketObject;
        private Text kitchenTicketTitle;
        private Text kitchenToastText;
        private GameObject kitchenPromptObject;
        private Text kitchenPromptText;

        private bool IsManualCooking => cookMode != KitchenCookMode.Auto;

        /// <summary>
        /// 시야 고정 패널(운영 현황, 매출 현황, 그만하기, UI 끄기)의 바깥쪽 이동량입니다.
        /// 식당 화면과 주방(패스스루) 화면이 같은 위치를 써서 가운데 시야를 비웁니다.
        /// 왼쪽 패널은 이 값만큼 더 왼쪽으로, 오른쪽 패널은 더 오른쪽으로 갑니다.
        /// </summary>
        private float KitchenEdgeOffset() => KitchenEdgeShift;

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
                HandleKitchenControllerTrigger();
                UpdateKitchenControllerPointers();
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
            bool secondary = false;
            if (rightHand.isValid &&
                rightHand.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.secondaryButton, out secondary))
            {
                down = secondary;
            }

            // 같은 B 버튼을 Input System 쪽 컨트롤로도 읽습니다. 둘 중 하나만 눌림으로 잡혀도 인정합니다.
            if (!down)
            {
                ButtonControl bButton = InputSystem.FindControl(
                    "<XRController>{RightHand}/secondaryButton") as ButtonControl;
                if (bButton != null && bButton.isPressed) down = true;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.bKey.isPressed) down = true;

            bool pressed = down && !kitchenButtonWasDown;
            kitchenButtonWasDown = down;
            if (pressed)
            {
                Debug.Log($"[Kitchen] B 입력 감지 - 주방 안={inKitchenView}, 주방 근처={IsNearKitchen()}");
                ToggleKitchenView();
            }
        }

        /// <summary>
        /// 컨트롤러 트리거로 주방 UI 버튼을 누릅니다. 이 프로젝트의 런타임 UI는 XRI 기본 UI 레이캐스트에
        /// 의존하지 않으므로(주문 말풍선도 직접 레이를 쏩니다), 같은 방식으로 레이가 닿은 버튼을 직접 누릅니다.
        /// 핸드트래킹 핀치는 HandPokeInteractor 가 이미 처리하므로 건너뜁니다.
        /// </summary>
        private void HandleKitchenControllerTrigger()
        {
            // 핸드트래킹 핀치 레이도 여기서 한 번 더 받습니다. HandPokeInteractor 가 이미 눌렀다면
            // KitchenPressAllowed 의 짧은 대기 시간이 두 번째 입력을 막아 중복으로 눌리지 않습니다.
            // 눈에 보이는 컨트롤러 레이(XRRayInteractor)의 실제 시작점과 방향을 우선 씁니다.
            // 그래야 화면에 보이는 레이가 가리키는 곳과 눌리는 곳이 같습니다.
            // 못 찾으면 기존 트리거 레이로 대신합니다.
            if (!TryGetKitchenControllerTriggerRay(out Ray ray) &&
                !XRControllerInputBootstrap.TryGetTriggerRayThisFrame(out ray))
            {
                return;
            }

            foreach (GameObject canvasObject in new[]
                     { kitchenTicketObject, kitchenPromptObject, earlyStopButtonObject })
            {
                if (canvasObject == null || !canvasObject.activeInHierarchy) continue;

                Button hit = FindKitchenButtonOnRay(canvasObject, ray);
                if (hit == null) continue;

                Debug.Log($"[Kitchen] 레이 클릭 → {canvasObject.name}/{hit.name}");
                hit.onClick.Invoke();
                return;
            }

            // 어디도 못 맞췄을 때, 원인을 볼 수 있게 각 패널까지의 거리와 패널 안 위치를 남깁니다.
            StringBuilder miss = new StringBuilder("[Kitchen] 레이 클릭했지만 닿은 버튼 없음");
            foreach (GameObject canvasObject in new[]
                     { kitchenTicketObject, kitchenPromptObject, earlyStopButtonObject })
            {
                if (canvasObject == null || !canvasObject.activeInHierarchy) continue;
                miss.Append($" | {canvasObject.name}: {DescribeKitchenRayHit(canvasObject, ray)}");
            }
            Debug.Log(miss.ToString());
        }

        private static string DescribeKitchenRayHit(GameObject canvasObject, Ray ray)
        {
            Transform canvasTransform = canvasObject.transform;
            Plane plane = new Plane(canvasTransform.forward, canvasTransform.position);
            if (!plane.Raycast(ray, out float distance)) return "평면과 평행하거나 반대쪽을 향함";

            RectTransform rect = canvasTransform as RectTransform;
            Vector3 local = canvasTransform.InverseTransformPoint(ray.GetPoint(distance));
            bool inside = rect != null && rect.rect.Contains(new Vector2(local.x, local.y));
            return $"거리 {distance:F2}m, 패널 안={inside}";
        }

        /// <summary>양손 컨트롤러의 트리거를 누른 순간, 그 손의 UI 레이 시작점과 방향을 돌려줍니다.</summary>
        private bool TryGetKitchenControllerTriggerRay(out Ray ray)
        {
            ray = default;

            bool leftDown = ReadKitchenTrigger(XRNode.LeftHand);
            bool rightDown = ReadKitchenTrigger(XRNode.RightHand);
            bool leftPressed = leftDown && !kitchenLeftTriggerWasDown;
            bool rightPressed = rightDown && !kitchenRightTriggerWasDown;
            kitchenLeftTriggerWasDown = leftDown;
            kitchenRightTriggerWasDown = rightDown;

            if (!leftPressed && !rightPressed) return false;

            foreach (XRRayInteractor interactor in FindObjectsByType<XRRayInteractor>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                // 순간이동용 인터랙터는 UI 상호작용이 꺼져 있어서 제외됩니다.
                if (!interactor.enableUIInteraction) continue;

                bool isLeft = IsKitchenLeftHand(interactor.transform);
                if ((isLeft && !leftPressed) || (!isLeft && !rightPressed)) continue;

                Transform origin = interactor.rayOriginTransform != null
                    ? interactor.rayOriginTransform
                    : interactor.transform;
                ray = new Ray(origin.position, origin.forward);
                return true;
            }

            return false;
        }

        private static bool ReadKitchenTrigger(XRNode node)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            bool value = false;
            return device.isValid &&
                   device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out value) &&
                   value;
        }

        private static bool IsKitchenLeftHand(Transform transform)
        {
            for (Transform current = transform; current != null; current = current.parent)
            {
                string name = current.name;
                if (name.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            }

            return false;
        }

        private static Button FindKitchenButtonOnRay(GameObject canvasObject, Ray ray)
        {
            Transform canvasTransform = canvasObject.transform;
            Plane plane = new Plane(canvasTransform.forward, canvasTransform.position);
            if (!plane.Raycast(ray, out float distance) || distance > KitchenRayMaxDistance) return null;

            Vector3 point = ray.GetPoint(distance);
            Button found = null;
            foreach (Button button in canvasObject.GetComponentsInChildren<Button>(false))
            {
                if (!button.isActiveAndEnabled || !button.interactable) continue;

                RectTransform rect = button.transform as RectTransform;
                if (rect == null) continue;

                Vector3 local = rect.InverseTransformPoint(point);
                if (rect.rect.Contains(new Vector2(local.x, local.y))) found = button;
            }

            return found;
        }

        /// <summary>같은 클릭이 레이 두 경로(XRI 기본 + 직접 레이)로 중복 처리되지 않게 막습니다.</summary>
        private bool KitchenPressAllowed()
        {
            if (Time.unscaledTime - kitchenLastPressTime < KitchenPressCooldown) return false;
            kitchenLastPressTime = Time.unscaledTime;
            return true;
        }

        /// <summary>B 버튼 또는 프롬프트 버튼: 들어가기/나가기. 직접 조리만은 나갈 수 없습니다.</summary>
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

            // 컨트롤러 레이와 핸드트래킹 핀치 레이도 UI 레이어로 옮겨 주방에서 보이게 합니다.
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

            // 식당 화면의 원래 위치로 되돌립니다.
            AttachEarlyStopButtonToVrCamera();

            Debug.Log("[Kitchen] 주방에서 나옴");
        }

        /// <summary>
        /// 주방 안에서 눌러야 하는 UI를 가리키는 레이 오브젝트를 UI 레이어로 옮깁니다.
        /// - 컨트롤러 레이: XRInteractorLineVisual 이 붙은 오브젝트
        /// - 핸드트래킹 핀치 레이: HandPokeInteractor 가 만드는 HandPointerRay/Dot, FingertipDot
        /// 핸드 포인터 오브젝트는 다른 스크립트가 늦게 만들 수 있어 주방 안에서는 주기적으로 다시 찾습니다.
        /// </summary>
        private void ScanKitchenRays()
        {
            nextKitchenRayScan = Time.time + 0.5f;

            MoveRootToUiLayerOnce(revenueDashboardObject);
            MoveRootToUiLayerOnce(earlyStopButtonObject);

            // 그만하기 버튼 위치는 만들 때 한 번만 정해지므로, 주방 안에서는 바깥 위치를 다시 적용합니다.
            AttachEarlyStopButtonToVrCamera();

            foreach (XRInteractorLineVisual lineVisual in FindObjectsByType<XRInteractorLineVisual>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                MoveRayToUiLayer(lineVisual.gameObject);
            }

            foreach (Transform candidate in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string candidateName = candidate.name;
                if (candidateName.StartsWith("HandPointerRay_") ||
                    candidateName.StartsWith("HandPointerDot_") ||
                    candidateName == "FingertipDot")
                {
                    MoveRayToUiLayer(candidate.gameObject);
                }
            }
        }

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

            // 주문 내역은 주방 안에서만 보입니다. 이때 운영 현황(왼쪽)은 가려지므로 같은 자리를 씁니다.
            AttachToHead(kitchenTicketObject, head,
                new Vector3(-0.48f - KitchenEdgeShift, -0.08f, 1.25f), 0.0011f);
            AttachToHead(kitchenPromptObject, head, new Vector3(0f, -0.34f, 1.0f), 0.0009f);

            // XRI 레이가 이 캔버스를 인식하려면 이벤트 카메라가 필요합니다. 비어 있으면 머리 카메라를 지정합니다.
            AssignKitchenEventCamera(kitchenTicketObject, head);
            AssignKitchenEventCamera(kitchenPromptObject, head);
            AssignKitchenEventCamera(earlyStopButtonObject, head);
            AssignKitchenEventCamera(revenueDashboardObject, head);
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
            string label;
            if (cookMode == KitchenCookMode.CookOnly)
            {
                show = false;
                label = string.Empty;
            }
            else if (inKitchenView)
            {
                show = true;
                label = "주방에서 나가기 (B)";
            }
            else
            {
                show = IsNearKitchen();
                label = kitchenPendingOrders.Count > 0
                    ? $"주방 들어가기 (B)\n<size=18>대기 주문 {kitchenPendingOrders.Count}건</size>"
                    : "주방 들어가기 (B)";
            }

            if (kitchenPromptObject.activeSelf != show) kitchenPromptObject.SetActive(show);
            if (show) kitchenPromptText.text = label;
        }

        private void UpdateKitchenTickets()
        {
            if (kitchenTicketObject == null) return;

            // 식당 화면의 다른 패널과 겹치지 않도록 주방 안에서만 보여 줍니다.
            if (kitchenTicketObject.activeSelf != inKitchenView)
                kitchenTicketObject.SetActive(inKitchenView);

            // 손님이 떠나 사라진 주문은 목록에서 뺍니다.
            kitchenPendingOrders.RemoveAll(order =>
                order == null || order.isFinished ||
                !tableOrders.TryGetValue(order.tableId, out TableOrderData current) ||
                current != order);

            for (int i = 0; i < kitchenTicketRows.Count; i++)
            {
                KitchenTicketRow row = kitchenTicketRows[i];
                bool has = i < kitchenPendingOrders.Count;
                if (row.root.activeSelf != has) row.root.SetActive(has);
                if (!has) continue;

                TableOrderData order = kitchenPendingOrders[i];
                // 일반 손님이 퇴장하는 시점까지의 남은 시간입니다. 기존 규칙과 같게
                // 조리시간 + 유예 + 위저드 제한시간 + 일반 손님 추가 대기로 계산합니다.
                // (제한시간 하나만 쓰면 "불만 뒤 기다려 주는 시간"이라 훨씬 짧게 나옵니다.)
                float limit = order.cookDuration + DelayGraceSeconds +
                    GetConfiguredComplaintTimeLimit(order) + GeneralExitExtraSeconds;
                float remaining = Mathf.Max(0f, limit - (Time.time - order.cookingStartedAt));
                int minutes = Mathf.FloorToInt(remaining / 60f);
                int seconds = Mathf.FloorToInt(remaining % 60f);

                StringBuilder builder = new StringBuilder();
                builder.Append($"<b>{order.tableId}번 테이블</b>   {minutes:00}:{seconds:00}\n");
                builder.Append($"<size=18>{BuildKitchenOrderLine(order)}</size>");
                row.label.text = builder.ToString();
                // 시간이 40% 이하로 줄면 줄이 서서히 붉어집니다. 손님이 나가 주문이 사라지면 줄을 비우고,
                // 다음 주문이 들어올 때는 이 값이 다시 0부터 시작해서 원래 색으로 돌아옵니다.
                float lateness = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((0.4f - remaining / Mathf.Max(1f, limit)) / 0.4f));
                row.label.color = Color.Lerp(HudInk, HudRed, lateness);
                if (row.background != null)
                    row.background.color = Color.Lerp(HudRowSurface, new Color(1f, 0.89f, 0.89f, 1f), lateness);
                if (row.accent != null)
                    row.accent.color = Color.Lerp(HudBlue, HudRed, lateness);
            }

            kitchenTicketTitle.text = kitchenPendingOrders.Count > 0
                ? $"주문 내역 ({kitchenPendingOrders.Count})"
                : "주문 내역";

            bool toast = Time.time < kitchenToastUntil;
            kitchenToastText.text = toast ? kitchenToastMessage : string.Empty;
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
            if (kitchenTicketObject != null) return;

            const float width = 520f;
            const float rowHeight = 112f;
            const float header = 64f;
            const float footer = 56f;
            float height = header + rowHeight * KitchenTicketRowCount + footer;

            kitchenTicketObject = CreateKitchenCanvas("KitchenTicketBoard", new Vector2(width, height));

            GameObject panel = CreateUiChild(kitchenTicketObject.transform, "Panel");
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            Stretch(panelRect);
            Image background = panel.AddComponent<Image>();
            background.raycastTarget = false;
            StyleHudCard(background, HudSurface);
            CreateHudHeader(panel.transform, 1f - header / height, HudBlue);

            kitchenTicketTitle = CreateKitchenText(panel.transform, "Title", "주문 내역", 30,
                FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetAnchors(kitchenTicketTitle.rectTransform, 0.04f, 1f - header / height, 0.96f, 1f);

            for (int i = 0; i < KitchenTicketRowCount; i++)
            {
                int rowIndex = i;
                float top = 1f - (header + rowHeight * i) / height;
                float bottom = 1f - (header + rowHeight * (i + 1)) / height;

                GameObject rowObject = CreateUiChild(panel.transform, $"Row{i}");
                SetAnchors(rowObject.GetComponent<RectTransform>(), 0.03f, bottom, 0.97f, top);
                Image rowBackground = rowObject.AddComponent<Image>();
                rowBackground.raycastTarget = false;
                StyleHudFace(rowBackground, HudRowSurface, HudRowRadius, true);

                // 줄 왼쪽의 파란 포인트 막대(위저드 목록 줄처럼)
                GameObject accentBar = CreateUiChild(rowObject.transform, "Accent");
                SetAnchors(accentBar.GetComponent<RectTransform>(), 0.012f, 0.2f, 0.03f, 0.8f);
                Image accentImage = accentBar.AddComponent<Image>();
                accentImage.raycastTarget = false;
                StyleHudFace(accentImage, HudBlue, 4, false);

                // 글자는 왼쪽 칸 안에서만 그리고(넘치면 잘라냄), 버튼은 오른쪽 칸을 따로 씁니다.
                Text label = CreateKitchenText(rowObject.transform, "Label", string.Empty, 24,
                    FontStyle.Normal, TextAnchor.MiddleLeft, HudInk);
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                SetAnchors(label.rectTransform, 0.04f, 0.06f, 0.58f, 0.94f);

                GameObject buttonObject = CreateUiChild(rowObject.transform, "SendButton");
                SetAnchors(buttonObject.GetComponent<RectTransform>(), 0.62f, 0.2f, 0.97f, 0.8f);
                Image buttonImage = buttonObject.AddComponent<Image>();
                StyleHudFace(buttonImage, HudBlue, HudButtonRadius, false);
                Button button = buttonObject.AddComponent<Button>();
                button.targetGraphic = buttonImage;
                WizardSkin.TintTransition(button);
                button.onClick.AddListener(() =>
                {
                    if (!KitchenPressAllowed()) return;
                    if (rowIndex < kitchenPendingOrders.Count)
                        SendOutKitchenOrder(kitchenPendingOrders[rowIndex]);
                });

                Text buttonText = CreateKitchenText(buttonObject.transform, "Text", "음식 내보내기", 20,
                    FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(buttonText.rectTransform);

                rowObject.SetActive(false);
                kitchenTicketRows.Add(new KitchenTicketRow
                {
                    root = rowObject,
                    label = label,
                    button = button,
                    background = rowBackground,
                    accent = accentImage
                });
            }

            kitchenToastText = CreateKitchenText(panel.transform, "Toast", string.Empty, 24,
                FontStyle.Bold, TextAnchor.MiddleCenter, HudBlue);
            SetAnchors(kitchenToastText.rectTransform, 0.04f, 0f, 0.96f, footer / height);
        }

        private void EnsureKitchenPrompt()
        {
            if (kitchenPromptObject != null) return;

            // 위저드의 파란 주요 버튼처럼: 파란 둥근 면 + 흰 글자. 다른 색은 쓰지 않습니다.
            kitchenPromptObject = CreateKitchenCanvas("KitchenPrompt", new Vector2(340f, 84f));

            GameObject buttonObject = CreateUiChild(kitchenPromptObject.transform, "EnterButton");
            Stretch(buttonObject.GetComponent<RectTransform>());
            Image image = buttonObject.AddComponent<Image>();
            StyleHudFace(image, HudBlue, HudButtonRadius + 4, false);
            WizardSkin.SoftShadow(buttonObject, 0.2f, 4f);
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            WizardSkin.TintTransition(button);
            button.onClick.AddListener(() =>
            {
                if (KitchenPressAllowed()) ToggleKitchenView();
            });

            kitchenPromptText = CreateKitchenText(buttonObject.transform, "Text", "주방 들어가기 (B)", 26,
                FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(kitchenPromptText.rectTransform, 0.04f, 0.05f, 0.96f, 0.95f);

            kitchenPromptObject.SetActive(false);
        }

        private GameObject CreateKitchenCanvas(string objectName, Vector2 size)
        {
            GameObject canvasObject = new GameObject(objectName);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 600;
            canvasObject.AddComponent<CanvasScaler>();
            canvasObject.AddComponent<GraphicRaycaster>();
            canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            canvasObject.GetComponent<RectTransform>().sizeDelta = size;
            return canvasObject;
        }

        private static GameObject CreateUiChild(Transform parent, string objectName)
        {
            GameObject child = new GameObject(objectName, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return child;
        }

        private Text CreateKitchenText(
            Transform parent, string objectName, string content, int fontSize,
            FontStyle style, TextAnchor alignment, Color color)
        {
            GameObject textObject = CreateUiChild(parent, objectName);
            Text text = textObject.AddComponent<Text>();
            text.font = GetKoreanUIFont();
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetAnchors(RectTransform rect, float minX, float minY, float maxX, float maxY)
        {
            rect.anchorMin = new Vector2(minX, minY);
            rect.anchorMax = new Vector2(maxX, maxY);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
