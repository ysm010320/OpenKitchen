using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Simulation
{
    /// <summary>
    /// 바퀴 달린 서빙 카트(선택 사용).
    ///
    /// 기존 낱개 서빙(손에 하나씩 들고 테이블에 놓기)은 그대로 두고, 원하면 카트로 여러 개를 한 번에 나를 수 있습니다.
    /// - 카트는 씬에 미리 놓여 있습니다(servingCartInScene, 2026-12-01). 예전처럼 실행 중에 새로 생기지 않습니다.
    ///   카트 모양은 Assets/Art/ServingCart/ServingCart.prefab 이고, 씬에서 위치를 옮겨도 됩니다.
    /// - 음식을 손에 든 채 카트를 누르거나(마우스·레이) 손에 든 음식을 카트 위 선반에 갖다 대면 카트에 실립니다(최대 6개).
    /// - 빈손으로 카트 손잡이(또는 카트)를 누르면 밀기 시작, 다시 누르면 그 자리에 세웁니다.
    ///   VR 에서는 손잡이 근처에서 그립(또는 핀치)을 해도 됩니다. 미는 동안 카트는 몸 앞에서 따라옵니다.
    /// - 카트를 테이블 가까이 가져가서 테이블이나 카트 위 음식을 누르면 그 테이블 주문이 한 번에 서빙됩니다.
    /// - 물 세트(물병·빈 컵 쟁반)도 양손으로 든 채 카트를 누르거나 카트에 갖다 대면 아래 선반에 실립니다(최대 4개).
    ///   테이블 가까이에서 테이블이나 카트 위 물 세트를 누르면 그 테이블에 물을 놓습니다. 여러 테이블 물을 한 번에 돌릴 수 있습니다.
    /// </summary>
    public partial class SimulationRunner
    {
        [Header("서빙 카트")]
        [Tooltip("끄면 씬에 놓인 서빙 카트를 숨깁니다. 카트는 쓰고 싶을 때만 쓰면 됩니다.")]
        public bool useServingCart = true;

        [Tooltip("씬에 미리 놓아 둔 서빙 카트(ServingCart 프리팹). 비어 있으면 카트를 쓰지 않습니다.")]
        public GameObject servingCartInScene;

        [Tooltip("카트에 실을 수 있는 음식 수")]
        public int servingCartCapacity = 6;

        [Tooltip("카트가 테이블 상판 가장자리에서 이 거리(m) 안이면 그 테이블에 서빙할 수 있습니다.")]
        public float servingCartServeReach = 1.1f;

        [Tooltip("카트 아래 선반에 실을 수 있는 물 세트(물병·빈 컵 쟁반) 수")]
        public int servingCartWaterCapacity = 4;

        // 카트 아래 선반에 실린 물 세트(테이블별)
        private readonly List<HospitalityItem> cartWaterSets = new List<HospitalityItem>();

        // 선반 높이는 카트 모델의 TopShelf·BottomShelf 윗면에서 읽습니다(모델을 바꿔도 싣는 높이가 맞게).
        private float cartTopShelfY = 1.0f;
        private float cartBottomShelfY = 0.43f;
        private float CartTopShelfY => cartTopShelfY;
        private float CartBottomShelfY => cartBottomShelfY;

        private sealed class CartFood
        {
            public int tableId;
            public FoodOrderUnit unit;
            public GameObject food;
            public float loadedTime;
        }

        private GameObject servingCart;
        private Transform servingCartHandle;
        private readonly List<CartFood> cartFoods = new List<CartFood>();
        private bool cartPushing;
        private float cartFloorY;
        private bool cartBound;
        private readonly bool[] cartGrabWasPressed = new bool[2];

        private const float CartPushDistance = 0.75f;

        private void UpdateServingCart()
        {
            if (!cartBound) BindSceneServingCart();
            if (servingCart == null) return;

            if (!useServingCart)
            {
                if (servingCart.activeSelf) servingCart.SetActive(false);
                return;
            }
            if (!servingCart.activeSelf) servingCart.SetActive(true);

            CleanupCartFoods();
            CleanupCartWaterSets();
            UpdateCartPushPose();
            UpdateCartClickInput();
            UpdateCartHandInput();
        }

        // ───────────────────────── 씬 카트 연결 ─────────────────────────

        /// <summary>씬에 놓인 카트를 찾아 손잡이·선반 높이를 읽습니다. 처음 한 번만 합니다.</summary>
        private void BindSceneServingCart()
        {
            cartBound = true;
            servingCart = servingCartInScene;
            if (servingCart == null)
            {
                Debug.LogWarning("[Cart] servingCartInScene 이 비어 있어 서빙 카트를 쓰지 않습니다.");
                return;
            }

            Transform root = servingCart.transform;
            servingCartHandle = root.Find("CartHandle");
            cartFloorY = root.position.y;

            Transform top = root.Find("TopShelf");
            Transform bottom = root.Find("BottomShelf");
            if (top != null) cartTopShelfY = top.localPosition.y + top.localScale.y * 0.5f;
            if (bottom != null) cartBottomShelfY = bottom.localPosition.y + bottom.localScale.y * 0.5f;
            Debug.Log($"[Cart] 씬 카트 연결: {root.position}, 윗선반 {cartTopShelfY:0.00}m, 아래 선반 {cartBottomShelfY:0.00}m");
            RefreshCartPushButton();
        }

        private GameObject cartPushButton;
        private int lastCartToggleFrame = -1;

        /// <summary>
        /// 손잡이 옆에 '밀기 / 멈추기' 카드를 띄웁니다(주문 받기 카드와 같은 모양). 레이·손가락·마우스로 누르면
        /// 밀기 ↔ 세우기가 바뀌고, 카드 글자도 바뀝니다(2026-12-01).
        /// </summary>
        private void RefreshCartPushButton()
        {
            if (servingCart == null) return;
            if (cartPushButton != null) Destroy(cartPushButton);

            // 손잡이 오른쪽 끝 바로 위. 작은 알약 모양 버튼 하나(글자 2자)라 밀 때 시야를 가리지 않습니다.
            cartPushButton = CreateCartPushPill(servingCart.transform,
                new Vector3(0.3f, CartTopShelfY + 0.3f, -0.42f),
                cartPushing ? "멈춤" : "밀기",
                cartPushing,
                () => SetCartPushing(!cartPushing));
        }

        /// <summary>
        /// 카트용 작은 버튼(약 13 × 6cm). 주문 받기 카드처럼 레이·손가락·마우스로 누를 수 있고, 한 번 누르면 한 번만 실행됩니다.
        /// </summary>
        private GameObject CreateCartPushPill(Transform parent, Vector3 localPosition, string label, bool active, Action onPress)
        {
            // 약 28 × 12cm. 글자는 짧게 두고 누르는 면은 레이로 맞히기 쉽게 넉넉히 둡니다.
            const float Width = 140f;
            const float Height = 60f;

            HudWindow window = HudWindow.Create("CartPushButton", new Vector2(Width, Height));
            window.SetMoveBarVisible(false);
            window.Canvas.sortingOrder = 160;

            GameObject canvasObject = window.gameObject;
            canvasObject.transform.SetParent(parent, false);
            canvasObject.transform.localPosition = localPosition;
            float parentScale = Mathf.Max(0.0001f, parent.lossyScale.x);
            canvasObject.transform.localScale = Vector3.one * (0.002f / parentScale);
            canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform content = window.Content;
            Image surface = content.GetComponent<Image>();
            Image pill = window.AddImage(content, new Rect(4f, 4f, Width - 8f, Height - 8f),
                active ? HudTheme.Role.DangerFill : HudTheme.Role.AccentFill, 20);
            window.AddText(pill.rectTransform, new Rect(0f, 0f, Width - 8f, Height - 8f), label, 24f,
                active ? HudTheme.Role.OnDanger : HudTheme.Role.OnAccent, TextAlignmentOptions.Center, true);

            bool pressed = false;
            Action pressOnce = () =>
            {
                if (pressed) return;
                pressed = true;
                AudioManager.Instance.PlayButtonClick();
                onPress?.Invoke();
            };

            Button button = canvasObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => pressOnce());

            BoxCollider collider = canvasObject.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            // 레이가 버튼 가장자리를 살짝 빗나가도 눌리게 판정 상자를 보이는 것보다 넓게 잡습니다.
            collider.size = new Vector3(Width + 60f, Height + 50f, 40f);

            HospitalityActionTarget target = canvasObject.AddComponent<HospitalityActionTarget>();
            target.onActivate = pressOnce;
            canvasObject.AddComponent<FoodPickupButtonBillboard>();

            WorldUiOverlay.SetLayerRecursive(canvasObject.transform, 0);
            WorldUiOverlay.Apply(canvasObject);
            IsdkCanvasInput.Attach(window.Canvas, 30f, enablePoke: true);
            return canvasObject;
        }

        // ───────────────────────── 밀기 ─────────────────────────

        private void SetCartPushing(bool pushing)
        {
            if (servingCart == null) return;
            // 레이·손가락·버튼이 한 프레임에 같이 눌러도 한 번만 바뀝니다.
            if (lastCartToggleFrame == Time.frameCount) return;
            lastCartToggleFrame = Time.frameCount;
            cartPushing = pushing;
            RefreshCartPushButton();
            ShowTrayHint(pushing
                ? "카트를 밀고 있어요.\n테이블 가까이에서 테이블을 누르면 서빙돼요. '멈추기'를 누르면 세워요."
                : "카트를 세웠어요.");
        }

        private void UpdateCartPushPose()
        {
            if (!cartPushing || servingCart == null || Camera.main == null) return;

            Transform head = Camera.main.transform;
            Vector3 forward = head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) return;
            forward.Normalize();

            // 손잡이가 몸 앞 CartPushDistance 에 오도록 카트 중심을 그 앞쪽에 둡니다.
            Vector3 target = head.position + forward * (CartPushDistance + 0.42f);
            target.y = cartFloorY;
            Quaternion targetRotation = Quaternion.LookRotation(forward, Vector3.up);

            float follow = 1f - Mathf.Exp(-10f * Time.deltaTime);
            Vector3 currentPosition = servingCart.transform.position;
            Quaternion currentRotation = servingCart.transform.rotation;
            Vector3 nextPosition = Vector3.Lerp(currentPosition, target, follow);
            Quaternion nextRotation = Quaternion.Slerp(currentRotation, targetRotation, follow);

            // 벽·카운터·테이블·손님에 부딪히면 그 앞에서 멈춥니다(통과하지 않음).
            // 돌면서 부딪히면 방향은 그대로 두고 위치만, 그래도 부딪히면 이번 프레임은 움직이지 않습니다.
            if (IsCartBlockedAt(nextPosition, nextRotation))
            {
                if (!IsCartBlockedAt(nextPosition, currentRotation))
                {
                    nextRotation = currentRotation;
                }
                else if (!IsCartBlockedAt(currentPosition, nextRotation))
                {
                    nextPosition = currentPosition;
                }
                else
                {
                    if (Time.time - lastCartBumpHintTime > 3f)
                    {
                        lastCartBumpHintTime = Time.time;
                        ShowTrayHint("카트가 부딪혔어요.\n방향을 돌려 밀어 주세요.");
                        XRControllerInputBootstrap.SendHaptic(true, 0.3f, 0.05f);
                        XRControllerInputBootstrap.SendHaptic(false, 0.3f, 0.05f);
                    }
                    return;
                }
            }

            servingCart.transform.SetPositionAndRotation(nextPosition, nextRotation);
        }

        private float lastCartBumpHintTime = -10f;
        private readonly Collider[] cartOverlapBuffer = new Collider[32];

        /// <summary>
        /// 카트 몸통(Body 충돌체)을 position/rotation 에 놓았을 때 다른 물체와 겹치는지 봅니다.
        /// 카트 자신, 카트에 실린 것, 플레이어(리그)와 손에 든 것, 트리거는 빼고, 바닥은 몸통이 바닥에서 떠 있어 걸리지 않습니다.
        /// </summary>
        private bool IsCartBlockedAt(Vector3 position, Quaternion rotation)
        {
            BoxCollider body = servingCart.transform.Find("Body")?.GetComponent<BoxCollider>();
            if (body == null) return false;

            Vector3 center = position + rotation * body.center;
            Vector3 halfExtents = body.size * 0.5f - Vector3.one * 0.01f;
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, cartOverlapBuffer, rotation,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            Transform playerRoot = Camera.main != null ? Camera.main.transform.root : null;
            for (int i = 0; i < count; i++)
            {
                Collider other = cartOverlapBuffer[i];
                if (other == null) continue;
                Transform t = other.transform;
                if (t.IsChildOf(servingCart.transform)) continue;
                if (playerRoot != null && t.IsChildOf(playerRoot)) continue;
                if (IsHeldObject(t)) continue;
                return true;
            }
            return false;
        }

        // ───────────────────────── 입력 ─────────────────────────

        /// <summary>마우스 클릭·컨트롤러/핀치 레이로 카트·테이블을 누른 것을 처리합니다.</summary>
        private void UpdateCartClickInput()
        {
            if (Camera.main == null) return;

            if (!XRControllerInputBootstrap.TryGetTriggerRayThisFrame(out Ray ray))
            {
                bool clicked = false;
#if ENABLE_LEGACY_INPUT_MANAGER
                clicked |= Input.GetMouseButtonDown(0);
#endif
#if ENABLE_INPUT_SYSTEM
                clicked |= UnityEngine.InputSystem.Mouse.current != null &&
                           UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
#endif
                if (!clicked) return;
                ray = GetMouseScreenRay();
            }

            RaycastHit[] hits = Physics.RaycastAll(ray, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            // 레이가 카트 몸통·손잡이를 먼저 지나더라도, 그 뒤에 카트의 '밀기 / 멈춤' 버튼이 걸려 있으면 버튼을 누릅니다.
            foreach (RaycastHit hit in hits)
            {
                if (cartPushButton == null || !hit.transform.IsChildOf(cartPushButton.transform)) continue;
                HospitalityActionTarget pushAction = hit.collider.GetComponentInParent<HospitalityActionTarget>();
                if (pushAction != null)
                {
                    pushAction.Activate();
                    return;
                }
            }

            foreach (RaycastHit hit in hits)
            {
                Transform hitTransform = hit.transform;
                if (IsHeldObject(hitTransform)) continue;

                // 카트의 '밀기 / 멈춤' 버튼: 응대 단계가 꺼져 있어도 눌리게 여기서도 실행합니다
                // (같은 프레임에 두 번 바뀌지 않게 SetCartPushing 이 막습니다). 다른 안내 카드는 응대 쪽이 처리합니다.
                HospitalityActionTarget action = hit.collider.GetComponentInParent<HospitalityActionTarget>();
                if (action != null)
                {
                    if (hitTransform.IsChildOf(servingCart.transform)) action.Activate();
                    return;
                }

                // 카트 위 음식을 누르면 그 음식을 손으로 꺼냅니다(PickupTableOrder 도 TryHandleCartFoodPick 으로 넘어옵니다).
                ReadyFoodItem foodHit = hit.collider.GetComponentInParent<ReadyFoodItem>();
                if (foodHit != null)
                {
                    TryHandleCartFoodPick(foodHit.tableId, foodHit.unit);
                    return;
                }

                // 카트에 실린 물 세트를 누르면 양손으로 꺼냅니다.
                HospitalityItem waterHit = hit.collider.GetComponentInParent<HospitalityItem>();
                if (waterHit != null && cartWaterSets.Contains(waterHit))
                {
                    TakeWaterSetFromCart(waterHit);
                    return;
                }

                if (hitTransform.IsChildOf(servingCart.transform))
                {
                    OnCartPressed(IsCartHandleTransform(hitTransform));
                    return;
                }

                RestaurantTable table = hit.collider.GetComponentInParent<RestaurantTable>();
                if (table != null)
                {
                    int tableId = FindTableId(table);
                    if (tableId >= 0) TryServeCartAtTable(tableId, true);
                    return;
                }
            }
        }

        private int FindTableId(RestaurantTable table)
        {
            foreach (KeyValuePair<int, RestaurantTable> pair in restaurantTables)
            {
                if (pair.Value == table) return pair.Key;
            }
            return -1;
        }

        private bool IsCartHandleTransform(Transform t)
        {
            return t == servingCartHandle || t.name == "CartHandle" || t.name == "HandleSolid" || t.name == "HandleBar";
        }

        /// <summary>
        /// 카트를 눌렀을 때: 무언가 들고 있으면 카트에 싣고, 빈손으로 손잡이를 누르면 밀기 ↔ 세우기를 바꿉니다.
        /// 몸통을 빈손으로 누르면 손잡이를 누르라고 알려 줍니다.
        /// </summary>
        private void OnCartPressed(bool onHandle)
        {
            if (LoadHeldWaterSetOnCart()) return;
            if (LoadHeldFoodOnCart()) return;
            // 미는 중에는 카트 어디를 눌러도 멈춥니다(움직이는 작은 버튼을 정확히 맞히기 어려워서).
            if (onHandle || cartPushing) SetCartPushing(!cartPushing);
            else ShowTrayHint("카트 손잡이나 '밀기'를 누르면 밀고,\n한 번 더 누르면 세워요.");
        }

        // 카트에서 방금 꺼낸 물건: 카트 영역을 한 번 벗어나기 전까지는 다시 자동으로 실리지 않게 합니다.
        private readonly HashSet<GameObject> cartJustTaken = new HashSet<GameObject>();
        // 카트에 실을 때 줄이기 전 원래 크기(꺼낼 때 되돌림)
        private readonly Dictionary<GameObject, Vector3> cartOriginalScales = new Dictionary<GameObject, Vector3>();

        private void RememberCartOriginalScale(GameObject target)
        {
            if (target != null && !cartOriginalScales.ContainsKey(target))
                cartOriginalScales[target] = target.transform.localScale;
        }

        private void RestoreCartOriginalScale(GameObject target)
        {
            if (target == null) return;
            if (cartOriginalScales.TryGetValue(target, out Vector3 scale)) target.transform.localScale = scale;
            cartOriginalScales.Remove(target);
        }

        /// <summary>카트에 실린 음식 하나를 빈손으로 꺼냅니다. 양손이 차 있으면 안내만 합니다.</summary>
        private bool TakeFoodFromCart(CartFood entry, Transform handOrigin = null)
        {
            if (entry == null || entry.food == null) return false;

            HeldFoodSlot slot = ResolveFreeHandSlot(handOrigin);
            if (slot == null)
            {
                ShowHospitalityHint("양손이 가득 찼어요.\n하나를 내려놓아 주세요.", 1.5f);
                return true;
            }

            cartFoods.Remove(entry);
            GameObject food = entry.food;
            RestoreCartOriginalScale(food);

            slot.orderTableId = entry.tableId;
            slot.unit = entry.unit;
            slot.foodObj = food;
            slot.isHolding = true;
            slot.isServed = false;

            Transform holdAnchor = FindFoodHoldAnchor(slot == leftHandFood);
            if (holdAnchor != null)
            {
                food.transform.SetParent(holdAnchor, false);
                food.transform.localPosition = Vector3.zero;
                food.transform.localRotation = Quaternion.identity;
            }
            cartJustTaken.Add(food);
            ArrangeCartFoods();

            XRControllerInputBootstrap.SendHaptic(slot == leftHandFood, 0.25f, 0.05f);
            ShowTrayHint($"{entry.unit.menuName}: {entry.tableId}번 테이블 주문입니다.");
            return true;
        }

        /// <summary>카트에 실린 물 세트를 양손으로 꺼냅니다. 두 손이 모두 비어 있어야 합니다.</summary>
        private void TakeWaterSetFromCart(HospitalityItem water)
        {
            if (water == null || !cartWaterSets.Contains(water)) return;
            if (rightHandFood.isHolding || leftHandFood.isHolding)
            {
                ShowHospitalityHint("물 세트는 양손으로 들어야 해요.\n손에 든 것을 먼저 내려놓아 주세요.", 1.5f);
                return;
            }

            cartWaterSets.Remove(water);
            RestoreCartOriginalScale(water.gameObject);
            water.onTray = false;
            water.isHeld = false;
            PickupWithBothHands(water, $"{WaterSetLabel}을 꺼냈어요.\n{water.tableId}번 테이블에 놓아 주세요.");
            cartJustTaken.Add(water.gameObject);
            ArrangeCartWaterSets();
        }

        /// <summary>VR 손 위치에서 가장 가까운(반경 안) 카트 위 물건을 찾습니다.</summary>
        private bool TryFindCartItemNear(Vector3 handPosition, float reach, out CartFood food, out HospitalityItem water)
        {
            food = null;
            water = null;
            float best = reach;
            foreach (CartFood entry in cartFoods)
            {
                if (entry.food == null) continue;
                Bounds b = GetRendererBounds(entry.food);
                float d = Vector3.Distance(b.ClosestPoint(handPosition), handPosition);
                if (d <= best) { best = d; food = entry; water = null; }
            }
            foreach (HospitalityItem set in cartWaterSets)
            {
                if (set == null) continue;
                Bounds b = GetVisibleRendererBounds(set.gameObject);
                float d = Vector3.Distance(b.ClosestPoint(handPosition), handPosition);
                if (d <= best) { best = d; water = set; food = null; }
            }
            return food != null || water != null;
        }

        /// <summary>양손으로 든 물 세트를 카트 아래 선반에 싣습니다. 실었으면 true 입니다.</summary>
        private bool LoadHeldWaterSetOnCart()
        {
            HospitalityItem water = GetHeldTwoHandItem();
            if (water == null || water.kind != HospitalityItem.Kind.WaterSet || servingCart == null) return false;

            if (cartWaterSets.Count >= Mathf.Max(1, servingCartWaterCapacity))
            {
                ShowTrayHint($"카트에 물 세트를 더 실을 수 없어요.\n(한 번에 {servingCartWaterCapacity}개)");
                return true;
            }

            ReleaseAllSlotsFor(water);
            water.isHeld = false;
            // 카트에 실린 동안은 일반 집기로 집히지 않습니다(누르거나 잡으면 카트에서 꺼내기로 처리).
            water.onTray = true;
            water.transform.SetParent(servingCart.transform, true);
            RememberCartOriginalScale(water.gameObject);
            water.transform.localRotation = Quaternion.identity;
            cartWaterSets.Add(water);
            ArrangeCartWaterSets();

            XRControllerInputBootstrap.SendHaptic(true, 0.2f, 0.05f);
            XRControllerInputBootstrap.SendHaptic(false, 0.2f, 0.05f);
            ShowTrayHint($"{water.tableId}번 테이블 {WaterSetLabel}을 카트에 실었어요.\n물 {cartWaterSets.Count}/{servingCartWaterCapacity}");
            return true;
        }

        /// <summary>카트 아래 선반에 2 × 2 로 놓습니다. 칸(약 0.22 × 0.36m)에 맞게 줄입니다.</summary>
        private void ArrangeCartWaterSets()
        {
            for (int i = 0; i < cartWaterSets.Count; i++)
            {
                HospitalityItem water = cartWaterSets[i];
                if (water == null) continue;

                water.transform.localRotation = Quaternion.identity;
                Bounds bounds = GetVisibleRendererBounds(water.gameObject);
                Vector3 size = servingCart.transform.InverseTransformVector(bounds.size);
                float fit = Mathf.Min(0.22f / Mathf.Max(0.01f, Mathf.Abs(size.x)), 0.36f / Mathf.Max(0.01f, Mathf.Abs(size.z)));
                if (fit < 1f)
                {
                    water.transform.localScale *= fit;
                    bounds = GetVisibleRendererBounds(water.gameObject);
                }

                int column = i % 2;
                int row = (i / 2) % 2;
                Vector3 local = new Vector3(column == 0 ? -0.12f : 0.12f, CartBottomShelfY, row == 0 ? -0.19f : 0.19f);
                Vector3 world = servingCart.transform.TransformPoint(local);
                water.transform.position += new Vector3(world.x - bounds.center.x, world.y - bounds.min.y,
                    world.z - bounds.center.z);
            }
        }

        /// <summary>테이블이 비었거나 이미 물이 놓인 세트는 카트에서 치웁니다.</summary>
        private void CleanupCartWaterSets()
        {
            bool changed = false;
            for (int i = cartWaterSets.Count - 1; i >= 0; i--)
            {
                HospitalityItem water = cartWaterSets[i];
                if (water == null || water.isDone)
                {
                    cartWaterSets.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed) ArrangeCartWaterSets();
        }

        // 손이 손잡이에 닿았다고 보는 거리(m), 같은 손으로 연달아 바뀌지 않게 하는 시간(초)
        private const float CartHandleTouchReach = 0.12f;
        private const float CartHandleTouchCooldown = 0.8f;
        private const float CartItemGrabReach = 0.25f;
        private readonly bool[] cartHandleTouching = new bool[2];
        private float lastCartHandleToggleTime = -10f;

        /// <summary>
        /// VR 손 입력:
        /// - 손에 든 음식·물 세트를 카트에 갖다 대면 실립니다(방금 꺼낸 것은 카트에서 한 번 벗어난 뒤부터).
        /// - 손잡이를 손으로 한 번 터치하면 밀기 시작, 한 번 더 터치하면 세웁니다(그립 필요 없음).
        /// - 카트 위 음식·물 세트 근처에서 그립(또는 핀치)하면 그 물건을 꺼냅니다.
        /// </summary>
        private void UpdateCartHandInput()
        {
            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                if (!slot.isHolding || slot.unit == null || slot.foodObj == null || slot.orderTableId < 0) continue;
                bool over = IsOverCartTopShelf(GetRendererBounds(slot.foodObj).center);
                if (cartJustTaken.Contains(slot.foodObj))
                {
                    if (!over) cartJustTaken.Remove(slot.foodObj);
                    continue;
                }
                if (over) LoadSlotOnCart(slot);
            }

            // 양손으로 든 물 세트를 카트 위(또는 아래 선반)에 갖다 대면 아래 선반에 실립니다.
            HospitalityItem heldWater = GetHeldTwoHandItem();
            if (heldWater != null && heldWater.kind == HospitalityItem.Kind.WaterSet && servingCart != null)
            {
                Vector3 local = servingCart.transform.InverseTransformPoint(
                    GetVisibleRendererBounds(heldWater.gameObject).center);
                bool over = Mathf.Abs(local.x) <= 0.4f && Mathf.Abs(local.z) <= 0.55f && local.y >= 0.2f && local.y <= 1.2f;
                if (cartJustTaken.Contains(heldWater.gameObject))
                {
                    if (!over) cartJustTaken.Remove(heldWater.gameObject);
                }
                else if (over)
                {
                    LoadHeldWaterSetOnCart();
                }
            }
            cartJustTaken.RemoveWhere(item => item == null);

            for (int hand = 0; hand < 2; hand++)
            {
                bool isLeft = hand == 0;
                Transform handAnchor = FindHandAnchor(isLeft);
                if (handAnchor == null) continue;

                // 손잡이 터치: 손이 손잡이에 새로 닿는 순간마다 밀기 ↔ 세우기
                if (servingCartHandle != null)
                {
                    bool touching = Vector3.Distance(handAnchor.position, servingCartHandle.position) <= CartHandleTouchReach;
                    if (touching && !cartHandleTouching[hand] &&
                        Time.time - lastCartHandleToggleTime >= CartHandleTouchCooldown &&
                        !rightHandFood.isHolding && !leftHandFood.isHolding)
                    {
                        lastCartHandleToggleTime = Time.time;
                        XRControllerInputBootstrap.SendHaptic(isLeft, 0.3f, 0.06f);
                        SetCartPushing(!cartPushing);
                    }
                    cartHandleTouching[hand] = touching;
                }

                // 카트 위 물건 꺼내기: 그 근처에서 그립·핀치를 누른 순간
                bool pressed = XRControllerInputBootstrap.IsGripPressed(isLeft);
                if (HandTrackingBridge.TryGet(isLeft, out _, out float pinch)) pressed |= pinch >= 0.8f;
                bool justPressed = pressed && !cartGrabWasPressed[hand];
                cartGrabWasPressed[hand] = pressed;
                if (!justPressed) continue;

                if (TryFindCartItemNear(handAnchor.position, CartItemGrabReach, out CartFood food, out HospitalityItem water))
                {
                    if (food != null)
                    {
                        if (Time.time - food.loadedTime >= CartRetakeDelay) TakeFoodFromCart(food, handAnchor);
                    }
                    else TakeWaterSetFromCart(water);
                }
            }
        }

        private bool IsOverCartTopShelf(Vector3 worldPoint)
        {
            if (servingCart == null) return false;
            Vector3 local = servingCart.transform.InverseTransformPoint(worldPoint);
            return Mathf.Abs(local.x) <= 0.3f && Mathf.Abs(local.z) <= 0.45f &&
                   local.y >= CartTopShelfY - 0.05f && local.y <= CartTopShelfY + 0.3f;
        }

        // ───────────────────────── 싣기 · 서빙 ─────────────────────────

        private bool LoadHeldFoodOnCart()
        {
            bool loaded = false;
            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                if (slot.isHolding && slot.unit != null && slot.foodObj != null && slot.orderTableId >= 0)
                {
                    loaded |= LoadSlotOnCart(slot);
                }
            }
            return loaded;
        }

        private bool LoadSlotOnCart(HeldFoodSlot slot)
        {
            if (cartFoods.Count >= Mathf.Max(1, servingCartCapacity))
            {
                ShowTrayHint($"카트가 가득 찼어요. (한 번에 {servingCartCapacity}개)");
                return false;
            }

            GameObject food = slot.foodObj;
            cartFoods.Add(new CartFood { tableId = slot.orderTableId, unit = slot.unit, food = food, loadedTime = Time.time });

            string menuName = slot.unit.menuName;
            int tableId = slot.orderTableId;

            // 손을 비웁니다(음식 오브젝트는 카트로 옮겨 계속 씁니다).
            slot.orderTableId = -1;
            slot.unit = null;
            slot.foodObj = null;
            slot.isHolding = false;
            slot.isServed = false;

            food.transform.SetParent(servingCart.transform, true);
            RememberCartOriginalScale(food);
            food.transform.localRotation = Quaternion.identity;
            ArrangeCartFoods();

            XRControllerInputBootstrap.SendHaptic(true, 0.2f, 0.05f);
            XRControllerInputBootstrap.SendHaptic(false, 0.2f, 0.05f);
            ShowTrayHint($"{menuName}({tableId}번)을 카트에 실었어요.\n카트 {cartFoods.Count}/{servingCartCapacity}");
            return true;
        }

        /// <summary>카트 윗선반에 2열 × 3행으로 놓습니다. 큰 음식은 선반 칸(약 0.2m)에 맞게 줄입니다.</summary>
        // 카트 윗선반 한 칸에 놓이는 음식의 가로·세로 중 긴 쪽 크기(m)
        private const float CartFoodCellSize = 0.24f;

        private void ArrangeCartFoods()
        {
            for (int i = 0; i < cartFoods.Count; i++)
            {
                GameObject food = cartFoods[i].food;
                if (food == null) continue;

                // 선반 칸(약 0.24m)을 꽉 채우는 크기로 맞춥니다(2026-12-01: 예전 0.2m 상한은 너무 작아 보였음).
                // 작은 그릇은 최대 1.4배까지 키우고, 큰 것(백반 판 등)은 줄입니다. 꺼내면 원래 크기로 돌아갑니다.
                if (cartOriginalScales.TryGetValue(food, out Vector3 original)) food.transform.localScale = original;
                Bounds bounds = GetRendererBounds(food);
                float longest = Mathf.Max(0.01f, Mathf.Max(bounds.size.x, bounds.size.z));
                float fit = Mathf.Min(CartFoodCellSize / longest, 1.4f);
                if (!Mathf.Approximately(fit, 1f))
                {
                    food.transform.localScale *= fit;
                    bounds = GetRendererBounds(food);
                }

                int column = i % 2;
                int row = (i / 2) % 3;
                int layer = i / 6;
                Vector3 local = new Vector3(column == 0 ? -0.125f : 0.125f, CartTopShelfY + layer * 0.14f,
                    -0.27f + row * 0.27f);
                Vector3 world = servingCart.transform.TransformPoint(local);
                food.transform.position += new Vector3(world.x - bounds.center.x, world.y - bounds.min.y,
                    world.z - bounds.center.z);
            }
        }

        /// <summary>카트가 테이블 가까이 있으면 실린 음식 중 그 테이블 주문을 모두 서빙합니다.</summary>
        private bool TryServeCartAtTable(int tableId, bool showHints)
        {
            if (servingCart == null || (cartFoods.Count == 0 && cartWaterSets.Count == 0)) return false;

            bool hasForTable = false;
            foreach (CartFood entry in cartFoods)
            {
                if (entry.tableId == tableId) { hasForTable = true; break; }
            }
            foreach (HospitalityItem water in cartWaterSets)
            {
                if (water != null && water.tableId == tableId) { hasForTable = true; break; }
            }
            if (!hasForTable) return false;

            if (!IsCartNearTable(tableId))
            {
                if (showHints) ShowTrayHint($"카트를 {tableId}번 테이블 가까이 밀고 가 주세요.");
                return false;
            }

            // 물 세트: 손으로 내려놓을 때와 같이 자리마다 빈 컵, 가운데에 물병을 놓습니다.
            int waterServed = 0;
            foreach (HospitalityItem water in new List<HospitalityItem>(cartWaterSets))
            {
                if (water == null || water.tableId != tableId) continue;
                cartWaterSets.Remove(water);
                PlaceWaterSetOnTable(water, tableId);
                water.isDone = true;
                Destroy(water.gameObject);
                waterServed++;
            }
            if (waterServed > 0)
            {
                ArrangeCartWaterSets();
                ShowHospitalityHint($"{tableId}번 테이블에 물을 놓았어요.", 1.5f);
            }

            int served = 0;
            foreach (CartFood entry in new List<CartFood>(cartFoods))
            {
                if (entry.tableId != tableId || entry.food == null || entry.unit == null) continue;

                // 기존 서빙 로직(손님 자리에 음식 놓기, 식사 시작 판정)을 그대로 씁니다.
                HeldFoodSlot slot = new HeldFoodSlot
                {
                    orderTableId = tableId,
                    unit = entry.unit,
                    foodObj = entry.food,
                    isHolding = true,
                    isServed = false
                };
                ServeHeldFood(slot, tableId);
                if (!slot.isHolding)
                {
                    cartFoods.Remove(entry);
                    served++;
                }
            }

            if (served > 0)
            {
                ArrangeCartFoods();
                XRControllerInputBootstrap.SendHaptic(true, 0.4f, 0.06f);
                XRControllerInputBootstrap.SendHaptic(false, 0.4f, 0.06f);
                ShowTrayHint(cartFoods.Count > 0
                    ? $"{tableId}번 테이블에 {served}개 서빙했어요. 카트에 {cartFoods.Count}개 남았어요."
                    : $"{tableId}번 테이블에 {served}개 서빙했어요.");
            }
            return served > 0 || waterServed > 0;
        }

        private bool IsCartNearTable(int tableId)
        {
            if (servingCart == null || !restaurantTables.TryGetValue(tableId, out RestaurantTable table) || table == null)
                return false;

            Vector3 cartPos = servingCart.transform.position;
            if (!TryGetTableTopBounds(table, out Bounds bounds))
            {
                Vector3 flat = table.transform.position - cartPos;
                flat.y = 0f;
                return flat.magnitude <= servingCartServeReach + 1.5f;
            }

            Vector3 closest = bounds.ClosestPoint(new Vector3(cartPos.x, bounds.center.y, cartPos.z));
            Vector3 gap = closest - cartPos;
            gap.y = 0f;
            // 카트 몸 길이의 절반(0.4m)만큼은 카트 끝이 더 가깝습니다. 판정은 넉넉하게 1m 더 둡니다(2026-12-01).
            return gap.magnitude <= servingCartServeReach + 1.4f;
        }

        /// <summary>
        /// PickupTableOrder 맨 앞에서 부릅니다. 카트에 실린 음식을 터치·누르면 그 음식을 손으로 꺼냅니다(2026-12-01).
        /// 방금 실은 음식은 손이 아직 닿아 있어도 바로 다시 꺼내지지 않게 잠깐 기다립니다. 카트 음식이면 true 입니다.
        /// </summary>
        private bool TryHandleCartFoodPick(int tableId, FoodOrderUnit unit, Transform handOrigin = null)
        {
            if (servingCart == null || unit == null) return false;
            foreach (CartFood entry in cartFoods)
            {
                if (entry.unit != unit) continue;
                if (Time.time - entry.loadedTime >= CartRetakeDelay) TakeFoodFromCart(entry, handOrigin);
                return true;
            }
            return false;
        }

        // 카트에 실은 뒤 이 시간(초) 안에는 터치로 다시 꺼내지지 않습니다.
        private const float CartRetakeDelay = 1.0f;

        /// <summary>손님이 나갔거나 다시 조리되는 주문의 음식은 카트에서 치웁니다.</summary>
        private void CleanupCartFoods()
        {
            bool changed = false;
            for (int i = cartFoods.Count - 1; i >= 0; i--)
            {
                CartFood entry = cartFoods[i];
                bool orderGone = !tableOrders.TryGetValue(entry.tableId, out TableOrderData order) || order == null ||
                                 order.incidentFailed;
                if (entry.food == null || entry.unit == null || entry.unit.isServed || orderGone ||
                    entry.unit.foodObject != entry.food)
                {
                    if (entry.food != null && (orderGone || entry.unit == null || entry.unit.foodObject != entry.food))
                        Destroy(entry.food);
                    cartFoods.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed) ArrangeCartFoods();
        }
    }
}
