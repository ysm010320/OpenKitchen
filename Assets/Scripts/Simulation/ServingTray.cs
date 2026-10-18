using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.XR.Interaction.Toolkit;

namespace Simulation
{
    /// <summary>
    /// 두 손으로 들어 나르는 서빙 쟁반입니다.
    /// - 카운터에 놓인 상태에서 음식을 최대 2개 담습니다.
    /// - 양쪽 손잡이를 각각 그립으로 잡으면 들어올려지고, 한 손이라도 놓으면 내려놓습니다.
    /// - 들고 있는 동안 기울기와 가속도로 음식이 미끄러지다 쏟아집니다(마찰 모델).
    /// - 테이블 위에 내려놓고 잠시 안정되면 해당 테이블 주문 음식이 손님 자리에 놓입니다.
    /// 에디터(컨트롤러 없음)에서는 G 키로 쟁반을 앞에 들고, Z/X 로 좌우, C/V 로 앞뒤로 기울여 볼 수 있습니다.
    /// </summary>
    public class ServingTray : MonoBehaviour
    {
        public const int Capacity = 2;

        private const float TrayLength = 0.7f;
        private const float TrayDepth = 0.4f;
        private const float TrayThickness = 0.02f;
        private const float HandleOffsetX = 0.37f;
        private static readonly float[] SlotX = { -0.17f, 0.17f };

        public sealed class TrayItem
        {
            public int tableId;
            public FoodOrderUnit unit;
            public GameObject food;
            public Vector3 centerLocal;
            public Vector3 baseLocal;
            public Vector2 slide;
            public Vector2 slideVelocity;
        }

        [Header("쏟음 판정")]
        [Tooltip("기울기의 tan 값이 이 수치를 넘으면 음식이 미끄러지기 시작합니다. 0.45 ≈ 24도")]
        public float staticFriction = 0.45f;
        [Tooltip("미끄러지는 중의 마찰입니다. 작을수록 한번 미끄러지면 멀리 갑니다.")]
        public float kineticFriction = 0.30f;
        [Tooltip("쟁반 중심에서 이 타원 밖으로 음식 중심이 나가면 쏟은 것으로 봅니다.")]
        public float edgeHalfX = 0.33f;
        public float edgeHalfZ = 0.18f;
        [Tooltip("가속도 계산 평활화 강도입니다. 클수록 반응이 빠르고 손 떨림에 민감합니다.")]
        public float accelSmoothing = 10f;
        [Tooltip("미끄러짐 한계 대비 이 비율을 넘으면 경고 진동을 시작합니다.")]
        [Range(0.1f, 0.95f)] public float warnStart = 0.6f;

        [Header("조작")]
        [Tooltip("양손이 모두 쟁반 중심에서 이 거리(m) 안이어야 그립으로 잡을 수 있습니다.")]
        public float grabRadius = 0.5f;
        [Tooltip("양손이 이 거리(m) 이상 떨어져 있어야 두 손으로 잡은 것으로 봅니다.")]
        public float minHandSeparation = 0.2f;
        [Tooltip("켜면 손이 쟁반 가까이 있을 때 1초마다 거리 정보를 콘솔에 출력합니다.")]
        public bool debugLog = true;
        [Tooltip("테이블에 내려놓고 이 시간이 지나면 서빙을 확정합니다.")]
        public float serveSettleSeconds = 0.5f;
        [Tooltip("서빙 후 빈 쟁반이 주방으로 돌아가기까지의 시간입니다.")]
        public float emptyReturnSeconds = 3f;

        public SimulationRunner runner;

        private readonly List<TrayItem> items = new List<TrayItem>();
        private Transform handleA;
        private Transform handleB;
        private Material[] handleMaterials;
        private Vector3 stationPosition;
        private Quaternion stationRotation;

        private Transform leftHand;
        private Transform rightHand;
        private float nextHandSearchTime;

        private bool virtualCarry;
        private Vector3 offsetPosition;
        private Quaternion offsetRotation;
        private float grabPitch;
        private float virtualRoll;
        private float virtualPitch;

        private Vector3 prevPosition;
        private Vector3 prevVelocity;
        private Vector3 smoothedAcceleration;
        private bool firstCarryFrame;
        private float hapticTimer;
        private float nextDebugLogTime;

        private int restTableId = -1;
        private float settleTime;
        private bool serveChecked;
        private float emptySince = -1f;

        private static float lastTeleportTime = -100f;

        /// <summary>
        /// 플레이어가 순간이동했을 때 호출합니다. 위치가 갑자기 바뀐 것을 급가속으로 읽어
        /// 쟁반의 음식을 쏟지 않도록 잠시 움직임 계산을 초기화합니다.
        /// </summary>
        public static void NotifyTeleport()
        {
            lastTeleportTime = Time.time;
        }

        public bool IsCarried { get; private set; }
        public IReadOnlyList<TrayItem> Items => items;
        public Vector3 StationPosition => stationPosition;
        public Quaternion StationRotation => stationRotation;

        public static ServingTray Create(
            SimulationRunner owner, Vector3 position, Quaternion rotation)
        {
            GameObject root = new GameObject("ServingTray");
            root.transform.SetPositionAndRotation(position, rotation);
            ServingTray tray = root.AddComponent<ServingTray>();
            tray.runner = owner;
            tray.stationPosition = position;
            tray.stationRotation = rotation;
            tray.BuildVisual();
            return tray;
        }

        public void SetStation(Vector3 position, Quaternion rotation)
        {
            stationPosition = position;
            stationRotation = rotation;
        }

        public bool Contains(FoodOrderUnit unit)
        {
            return items.Exists(item => item.unit == unit);
        }

        /// <summary>쟁반이 놓여 있는 상태에서 음식을 빈 슬롯에 올립니다.</summary>
        public bool TryAddItem(int tableId, FoodOrderUnit unit, GameObject food)
        {
            if (IsCarried || food == null || items.Count >= Capacity)
            {
                return false;
            }

            int slot = -1;
            for (int s = 0; s < Capacity && slot < 0; s++)
            {
                float slotX = SlotX[s];
                if (!items.Exists(i => Mathf.Abs(i.baseLocal.x - slotX) < 0.12f))
                {
                    slot = s;
                }
            }
            if (slot < 0) return false;

            // 담긴 음식이 손이나 다른 트리거에 다시 집히지 않게 상호작용을 끕니다.
            foreach (XRSimpleInteractable interactable in
                     food.GetComponentsInChildren<XRSimpleInteractable>(true))
            {
                Destroy(interactable);
            }
            foreach (ReadyFoodItem pickup in food.GetComponentsInChildren<ReadyFoodItem>(true))
            {
                Destroy(pickup);
            }
            foreach (Collider foodCollider in food.GetComponentsInChildren<Collider>(true))
            {
                foodCollider.enabled = false;
            }
            foreach (Rigidbody body in food.GetComponentsInChildren<Rigidbody>(true))
            {
                body.useGravity = false;
                body.isKinematic = true;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            food.transform.SetParent(transform, true);
            food.transform.rotation = transform.rotation;

            Vector3 slotWorld = transform.TransformPoint(
                new Vector3(SlotX[slot], TrayThickness * 0.5f, 0f));
            Bounds bounds = GetBounds(food);
            food.transform.position += slotWorld -
                new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            bounds = GetBounds(food);
            items.Add(new TrayItem
            {
                tableId = tableId,
                unit = unit,
                food = food,
                centerLocal = transform.InverseTransformPoint(bounds.center),
                baseLocal = food.transform.localPosition
            });
            return true;
        }

        /// <summary>목록에서만 뺍니다. 음식 오브젝트는 건드리지 않습니다.</summary>
        public void RemoveItem(TrayItem item)
        {
            items.Remove(item);
        }

        public void ReturnToStation()
        {
            IsCarried = false;
            restTableId = -1;
            emptySince = -1f;
            transform.SetPositionAndRotation(stationPosition, stationRotation);
        }

        private void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            ResolveHands();
            bool hasHands = leftHand != null && rightHand != null;

            if (IsCarried)
            {
                UpdateCarried(dt, hasHands);
            }
            else
            {
                UpdateResting(hasHands);
            }

            UpdateHandleHighlight(hasHands);
        }

        private void ResolveHands()
        {
            if ((leftHand != null && rightHand != null) || Time.time < nextHandSearchTime)
            {
                return;
            }

            nextHandSearchTime = Time.time + 1f;
            if (leftHand == null)
            {
                GameObject found = GameObject.Find("LeftControllerAnchor");
                if (found != null) leftHand = found.transform;
            }
            if (rightHand == null)
            {
                GameObject found = GameObject.Find("RightControllerAnchor");
                if (found != null) rightHand = found.transform;
            }
        }

        private void UpdateResting(bool hasHands)
        {
            // 서빙 확정: 테이블에 내려놓고 잠시 안정되면 맞는 테이블의 음식을 자리에 놓습니다.
            if (restTableId >= 0 && !serveChecked && items.Count > 0 &&
                Time.time - settleTime >= serveSettleSeconds)
            {
                serveChecked = true;
                runner?.TrayServeAtTable(this, restTableId);
            }

            // 비어 있는 쟁반은 잠시 뒤 주방으로 돌아갑니다.
            if (restTableId >= 0 && items.Count == 0)
            {
                if (emptySince < 0f) emptySince = Time.time;
                else if (Time.time - emptySince >= emptyReturnSeconds) ReturnToStation();
            }
            else
            {
                emptySince = -1f;
            }

            for (int i = 0; i < items.Count; i++)
            {
                items[i].slide = Vector2.zero;
                items[i].slideVelocity = Vector2.zero;
                if (items[i].food != null)
                {
                    items[i].food.transform.localPosition = items[i].baseLocal;
                }
            }

            if (hasHands)
            {
                if (XRControllerInputBootstrap.IsGripPressed(true) &&
                    XRControllerInputBootstrap.IsGripPressed(false) &&
                    BothHandsOnHandles())
                {
                    BeginCarry(false);
                }
            }
            else if (WasDebugKeyPressed(DebugKey.Carry) && Camera.main != null)
            {
                BeginCarry(true);
            }
        }

        /// <summary>
        /// 두 손이 모두 쟁반 근처(grabRadius)에 있고 서로 어느 정도 떨어져 있으면 잡을 수 있습니다.
        /// 손잡이 정확한 위치에 맞추지 않아도 됩니다.
        /// </summary>
        private bool BothHandsOnHandles()
        {
            Vector3 center = transform.position;
            float leftDistance = Vector3.Distance(leftHand.position, center);
            float rightDistance = Vector3.Distance(rightHand.position, center);
            float betweenHands = Vector3.Distance(leftHand.position, rightHand.position);

            LogDiagnostics(leftDistance, rightDistance, betweenHands);

            return leftDistance <= grabRadius &&
                   rightDistance <= grabRadius &&
                   betweenHands >= minHandSeparation;
        }

        private void LogDiagnostics(float leftDistance, float rightDistance, float betweenHands)
        {
            if (!debugLog || Time.time < nextDebugLogTime) return;
            if (Mathf.Min(leftDistance, rightDistance) > 2f) return;

            nextDebugLogTime = Time.time + 1f;
            Debug.Log(
                $"[Tray] 왼손→쟁반 {leftDistance:0.00}m, 오른손→쟁반 {rightDistance:0.00}m, " +
                $"양손 간격 {betweenHands:0.00}m (기준 {grabRadius:0.00}m 이내, 간격 {minHandSeparation:0.00}m 이상) " +
                $"그립 L={XRControllerInputBootstrap.IsGripPressed(true)} R={XRControllerInputBootstrap.IsGripPressed(false)} " +
                $"손 스케일={leftHand.lossyScale.x:0.00}");
        }

        private void BeginCarry(bool useVirtual)
        {
            IsCarried = true;
            virtualCarry = useVirtual;
            restTableId = -1;
            emptySince = -1f;
            serveChecked = false;
            virtualRoll = 0f;
            virtualPitch = 0f;

            if (!useVirtual && ComputeHandsPose(out Vector3 mid, out Quaternion rot, out float pitch))
            {
                grabPitch = pitch;
                offsetPosition = Quaternion.Inverse(rot) * (transform.position - mid);
                offsetRotation = Quaternion.Inverse(rot) * transform.rotation;
            }

            prevPosition = transform.position;
            prevVelocity = Vector3.zero;
            smoothedAcceleration = Vector3.zero;
            firstCarryFrame = true;
            hapticTimer = 0f;
            XRControllerInputBootstrap.SendHaptic(true, 0.3f, 0.08f);
            XRControllerInputBootstrap.SendHaptic(false, 0.3f, 0.08f);
        }

        private void UpdateCarried(float dt, bool hasHands)
        {
            if (virtualCarry)
            {
                if (Camera.main == null || WasDebugKeyPressed(DebugKey.Carry))
                {
                    EndCarry();
                    return;
                }
                ApplyVirtualPose(dt);
            }
            else
            {
                if (!hasHands ||
                    !XRControllerInputBootstrap.IsGripPressed(true) ||
                    !XRControllerInputBootstrap.IsGripPressed(false) ||
                    !ComputeHandsPose(out Vector3 mid, out Quaternion rot, out float pitch))
                {
                    EndCarry();
                    return;
                }

                // 두 컨트롤러가 함께 위/아래로 기울어진 만큼 쟁반 앞뒤도 기울입니다.
                rot *= Quaternion.AngleAxis(-(pitch - grabPitch), Vector3.right);
                transform.SetPositionAndRotation(
                    mid + rot * offsetPosition, rot * offsetRotation);
            }

            TrackMotion(dt);
            UpdateItems(dt);
        }

        private void ApplyVirtualPose(float dt)
        {
            Transform cam = Camera.main.transform;
            Vector3 flatForward = cam.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            virtualRoll += 60f * dt * (DebugAxis(DebugKey.RollRight) - DebugAxis(DebugKey.RollLeft));
            virtualPitch += 60f * dt * (DebugAxis(DebugKey.PitchForward) - DebugAxis(DebugKey.PitchBack));

            // 쟁반의 긴 축(x)이 시선과 직각(좌우)이 되도록 합니다.
            Quaternion facing = Quaternion.LookRotation(flatForward, Vector3.up);
            Quaternion rot = facing * Quaternion.Euler(virtualPitch, 0f, -virtualRoll);
            Vector3 pos = cam.position + flatForward * 0.65f + Vector3.down * 0.45f;
            transform.SetPositionAndRotation(pos, rot);
        }

        private void TrackMotion(float dt)
        {
            Vector3 position = transform.position;

            // 순간이동 직후에는 위치 변화를 움직임으로 보지 않고 기준만 다시 잡습니다.
            if (Time.time - lastTeleportTime < 0.15f)
            {
                prevPosition = position;
                prevVelocity = Vector3.zero;
                smoothedAcceleration = Vector3.zero;
                firstCarryFrame = true;
                return;
            }

            Vector3 velocity = (position - prevPosition) / dt;
            Vector3 acceleration = firstCarryFrame ? Vector3.zero : (velocity - prevVelocity) / dt;
            firstCarryFrame = false;

            float blend = 1f - Mathf.Exp(-accelSmoothing * dt);
            smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, acceleration, blend);
            smoothedAcceleration = Vector3.ClampMagnitude(smoothedAcceleration, 40f);

            prevPosition = position;
            prevVelocity = velocity;
        }

        private bool ComputeHandsPose(out Vector3 mid, out Quaternion rot, out float pitch)
        {
            mid = Vector3.zero;
            rot = Quaternion.identity;
            pitch = 0f;
            if (leftHand == null || rightHand == null) return false;

            Vector3 left = leftHand.position;
            Vector3 right = rightHand.position;
            Vector3 across = right - left;
            if (across.sqrMagnitude < 0.0001f) return false;
            across.Normalize();

            Vector3 forward = Vector3.Cross(across, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) return false;
            forward.Normalize();
            Vector3 up = Vector3.Cross(forward, across).normalized;

            mid = (left + right) * 0.5f;
            rot = Quaternion.LookRotation(forward, up);
            pitch = (PitchOf(leftHand) + PitchOf(rightHand)) * 0.5f;
            return true;
        }

        private static float PitchOf(Transform controller)
        {
            return Mathf.Asin(Mathf.Clamp(controller.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private void UpdateItems(float dt)
        {
            if (items.Count == 0) return;

            // 쟁반과 함께 움직이는 좌표계에서 음식이 받는 겉보기 중력입니다.
            Vector3 gravityLocal = transform.InverseTransformDirection(Physics.gravity);
            Vector3 accelLocal = transform.InverseTransformDirection(smoothedAcceleration);
            Vector3 effective = gravityLocal - accelLocal;
            float normal = -effective.y;
            Vector2 lateral = new Vector2(effective.x, effective.z);

            float worstRatio = 0f;
            List<TrayItem> spilled = null;

            foreach (TrayItem item in items)
            {
                if (item.food == null) continue;

                // 거의 자유낙하하거나 뒤집히면 바로 쏟습니다.
                if (normal < 1f)
                {
                    (spilled ??= new List<TrayItem>()).Add(item);
                    continue;
                }

                bool sliding = item.slideVelocity.sqrMagnitude > 0.0001f;
                float limit = (sliding ? kineticFriction : staticFriction) * normal;
                worstRatio = Mathf.Max(worstRatio, lateral.magnitude / (staticFriction * normal));

                if (!sliding && lateral.magnitude <= limit)
                {
                    continue;
                }

                Vector2 direction = sliding ? item.slideVelocity.normalized : lateral.normalized;
                Vector2 acceleration = lateral - direction * kineticFriction * normal;
                item.slideVelocity += acceleration * dt;
                if (sliding && Vector2.Dot(item.slideVelocity, direction) < 0f)
                {
                    item.slideVelocity = Vector2.zero;
                }
                item.slide += item.slideVelocity * dt;

                float ex = (item.centerLocal.x + item.slide.x) / edgeHalfX;
                float ez = (item.centerLocal.z + item.slide.y) / edgeHalfZ;
                if (ex * ex + ez * ez >= 1f)
                {
                    (spilled ??= new List<TrayItem>()).Add(item);
                }
            }

            foreach (TrayItem item in items)
            {
                if (item.food == null) continue;
                item.food.transform.localPosition =
                    item.baseLocal + new Vector3(item.slide.x, 0f, item.slide.y);
            }

            if (spilled != null)
            {
                foreach (TrayItem item in spilled)
                {
                    Spill(item);
                }
                XRControllerInputBootstrap.SendHaptic(true, 1f, 0.3f);
                XRControllerInputBootstrap.SendHaptic(false, 1f, 0.3f);
                return;
            }

            hapticTimer -= dt;
            if (worstRatio > warnStart && hapticTimer <= 0f)
            {
                float strength = Mathf.InverseLerp(warnStart, 1f, worstRatio);
                float amplitude = Mathf.Lerp(0.1f, 0.7f, strength);
                XRControllerInputBootstrap.SendHaptic(true, amplitude, 0.1f);
                XRControllerInputBootstrap.SendHaptic(false, amplitude, 0.1f);
                hapticTimer = 0.12f;
            }
        }

        private void Spill(TrayItem item)
        {
            items.Remove(item);
            GameObject food = item.food;
            if (food != null)
            {
                Vector3 launch = prevVelocity + transform.TransformDirection(
                    new Vector3(item.slideVelocity.x, 0f, item.slideVelocity.y));

                Bounds bounds = GetBounds(food);
                food.transform.SetParent(null, true);

                BoxCollider box = food.AddComponent<BoxCollider>();
                box.center = food.transform.InverseTransformPoint(bounds.center);
                box.size = bounds.size;

                Rigidbody body = food.GetComponent<Rigidbody>();
                if (body == null) body = food.AddComponent<Rigidbody>();
                body.isKinematic = false;
                body.useGravity = true;
                body.linearVelocity = launch;

                Destroy(food, 4f);
            }

            item.food = null;
            runner?.OnTrayItemSpilled(item);
        }

        private void SpillAll()
        {
            foreach (TrayItem item in new List<TrayItem>(items))
            {
                Spill(item);
            }
        }

        private void EndCarry()
        {
            IsCarried = false;
            XRControllerInputBootstrap.SendHaptic(true, 0.3f, 0.08f);
            XRControllerInputBootstrap.SendHaptic(false, 0.3f, 0.08f);

            if (runner != null &&
                runner.ResolveTrayDrop(this, out Vector3 position, out Quaternion rotation, out int tableId))
            {
                transform.SetPositionAndRotation(position, rotation);
                restTableId = tableId;
                settleTime = Time.time;
                serveChecked = false;
                return;
            }

            // 허공이나 바닥에 놓으면 담긴 음식을 모두 쏟고 쟁반은 주방으로 돌아갑니다.
            SpillAll();
            ReturnToStation();
        }

        private void BuildVisual()
        {
            Color wood = new Color(0.55f, 0.38f, 0.22f);
            Color handleColor = new Color(0.35f, 0.24f, 0.14f);

            CreatePiece("TrayBase", new Vector3(0f, 0f, 0f),
                new Vector3(TrayLength, TrayThickness, TrayDepth), wood);

            handleA = CreatePiece("HandleA", new Vector3(-HandleOffsetX, 0.03f, 0f),
                new Vector3(0.06f, 0.05f, 0.16f), handleColor).transform;
            handleB = CreatePiece("HandleB", new Vector3(HandleOffsetX, 0.03f, 0f),
                new Vector3(0.06f, 0.05f, 0.16f), handleColor).transform;

            handleMaterials = new[]
            {
                handleA.GetComponent<Renderer>().material,
                handleB.GetComponent<Renderer>().material
            };
        }

        private GameObject CreatePiece(string pieceName, Vector3 localPosition, Vector3 size, Color color)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = pieceName;
            piece.transform.SetParent(transform, false);
            piece.transform.localPosition = localPosition;
            piece.transform.localScale = size;

            // 손과 트리거에 간섭하지 않도록 충돌체는 쓰지 않습니다. 잡기는 거리로 판정합니다.
            Collider pieceCollider = piece.GetComponent<Collider>();
            if (pieceCollider != null) Destroy(pieceCollider);

            Renderer pieceRenderer = piece.GetComponent<Renderer>();
            pieceRenderer.material.color = color;
            return piece;
        }

        private void UpdateHandleHighlight(bool hasHands)
        {
            if (handleMaterials == null || handleA == null || handleB == null) return;

            Color idle = new Color(0.35f, 0.24f, 0.14f);
            Color near = new Color(1f, 0.85f, 0.2f);
            Color held = new Color(0.3f, 0.9f, 0.4f);

            Transform[] handles = { handleA, handleB };
            for (int i = 0; i < handles.Length; i++)
            {
                Color color = idle;
                if (IsCarried)
                {
                    color = held;
                }
                else if (hasHands &&
                         (Vector3.Distance(leftHand.position, transform.position) <= grabRadius ||
                          Vector3.Distance(rightHand.position, transform.position) <= grabRadius))
                {
                    color = near;
                }
                handleMaterials[i].color = color;
            }
        }

        public static Bounds GetBounds(GameObject target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(target.transform.position, Vector3.one * 0.2f);
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds;
        }

        private enum DebugKey { Carry, RollLeft, RollRight, PitchForward, PitchBack }

        private static bool WasDebugKeyPressed(DebugKey key)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && key == DebugKey.Carry && keyboard.gKey.wasPressedThisFrame;
#else
            return key == DebugKey.Carry && Input.GetKeyDown(KeyCode.G);
#endif
        }

        private static float DebugAxis(DebugKey key)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return 0f;
            switch (key)
            {
                case DebugKey.RollLeft: return keyboard.zKey.isPressed ? 1f : 0f;
                case DebugKey.RollRight: return keyboard.xKey.isPressed ? 1f : 0f;
                case DebugKey.PitchForward: return keyboard.cKey.isPressed ? 1f : 0f;
                case DebugKey.PitchBack: return keyboard.vKey.isPressed ? 1f : 0f;
                default: return 0f;
            }
#else
            switch (key)
            {
                case DebugKey.RollLeft: return Input.GetKey(KeyCode.Z) ? 1f : 0f;
                case DebugKey.RollRight: return Input.GetKey(KeyCode.X) ? 1f : 0f;
                case DebugKey.PitchForward: return Input.GetKey(KeyCode.C) ? 1f : 0f;
                case DebugKey.PitchBack: return Input.GetKey(KeyCode.V) ? 1f : 0f;
                default: return 0f;
            }
#endif
        }
    }
}
