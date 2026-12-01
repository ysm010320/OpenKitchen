using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Simulation
{
    /// <summary>
    /// 플레이어의 이동과 XR 카메라 높이를 관리하는 클래스
    ///
    /// 주요 기능
    /// - 키보드 WASD 및 방향키 이동
    /// - XR 컨트롤러 왼쪽 스틱 이동
    /// - 카메라가 바라보는 방향을 기준으로 이동
    /// - 상호작용 단계에서만 이동 허용
    /// - XR 카메라의 높이를 지정된 값으로 유지
    ///
    /// Legacy Input Manager와 New Input System을
    /// 모두 지원하도록 구성되어 있음
    /// </summary>
    public class PlayerLocomotion : MonoBehaviour
    {
        [Header("이동 속도")]
        public float moveSpeed = 3f;

        public enum TurnMode
        {
            [Tooltip("스틱을 기울이는 동안 연속으로 부드럽게 돕니다.")]
            Smooth,
            [Tooltip("스틱을 한 번 밀 때마다 정해진 각도만큼 툭 끊어서 돕니다. 멀미가 가장 적습니다.")]
            Snap
        }

        [Header("회전 방식")]
        [Tooltip("Snap 이면 스틱을 한 번 밀 때마다 아래 각도만큼 끊어서 돕니다.")]
        public TurnMode turnMode = TurnMode.Snap;

        [Tooltip("스냅 회전 각도(도). 15 또는 30을 권장합니다.")]
        public float snapTurnAngle = 30f;

        [Tooltip("스틱을 이 정도 이상 밀면 스냅 회전이 한 번 일어납니다.")]
        [Range(0.3f, 0.95f)] public float snapStickThreshold = 0.7f;

        [Tooltip("스틱을 이 정도 이하로 되돌려야 다음 스냅 회전이 가능합니다.")]
        [Range(0.05f, 0.6f)] public float snapResetThreshold = 0.3f;

        [Header("회전 속도 (Smooth 방식일 때)")]
        public float turnSpeed = 75f;

        [Header("컨트롤러 스틱 데드존")]
        [Range(0f, 0.9f)]
        public float stickDeadzone = 0.15f;

        [Header("이동 가능 여부")]
        public bool isInteractivePhase = false;

        [Header("이동 기준 카메라")]
        public Transform xrCamera;

        [Header("카메라 높이 조절")]
        public bool applyCameraHeight = true;

        [Tooltip("PC 모드에서 식당 바닥부터 눈까지의 높이(m). 기존 눈높이 1.556m + 0.3m")]
        public float cameraHeight = 1.856f;

        [Header("XR 바닥 높이 맞춤")]
        [Tooltip("XR 실행 중에만 카메라의 부모(TrackingSpace)를 내려서 헤드셋의 바닥을 식당 바닥에 맞춥니다. " +
                 "그러면 눈높이 = 식당 바닥 + 실제로 헤드셋을 쓴 높이가 됩니다. PC 모드에는 영향이 없습니다.")]
        public bool alignXrFloor = true;

        [Tooltip("식당 바닥의 월드 Y 높이")]
        public float xrFloorWorldY = 0f;

        [Tooltip("XR 눈높이에 추가로 더하는 높이(m). 실제로 쓴 높이 + 이 값이 됩니다. 눈높이를 맞추기 전까지만 씁니다.")]
        public float xrExtraHeight = 0.3f;

        [Header("XR 눈높이 맞추기")]
        [Tooltip("시작할 때와 설정 창 '다시 맞추기'에서 맞추는 눈높이(식당 바닥부터, m). " +
                 "SimulationRunner 가 남자 손님 눈높이(모델 눈높이 × 손님 크기)로 넣어 줍니다.")]
        public float avatarEyeHeight = 1.9f;

        [Header("손님과의 충돌")]
        [Tooltip("걷는 손님과 이 간격(m)보다 가까워지면 플레이어를 밀어냅니다.")]
        [Min(0f)] public float guestPushPadding = 0.05f;

        [Tooltip("한 프레임에 밀려나는 최대 거리(m)")]
        [Min(0.01f)] public float maxGuestPushPerFrame = 0.25f;

        [Header("손님 사이 끼임 탈출")]
        [Tooltip("이동 입력을 넣는데 이 시간(초) 동안 못 움직이면 사방이 막혔는지 검사합니다.")]
        [Min(0.1f)] public float stuckDetectSeconds = 1f;

        [Tooltip("이 거리(m)보다 적게 움직였으면 못 움직인 것으로 봅니다.")]
        [Min(0.01f)] public float stuckMoveThreshold = 0.05f;

        [Tooltip("각 방향으로 이 거리(m)만큼 비어 있어야 빠져나갈 수 있는 방향으로 봅니다.")]
        [Min(0.1f)] public float escapeProbeDistance = 0.5f;

        [Tooltip("통과했던 손님과 이 간격(m) 이상 떨어지면 충돌을 다시 켭니다.")]
        [Min(0f)] public float escapeReleasePadding = 0.1f;

        [Header("Meta 이동 입력 (헤드셋)")]
        [Tooltip("Meta 이동(FirstPersonLocomotor)과 같은 가속: 스틱 입력 × 이 값만큼 속도가 붙습니다. Meta 기본값 5 × 30 = 150")]
        public float externalAcceleration = 150f;

        [Tooltip("Meta 이동과 같은 감속(바닥 마찰). 클수록 빨리 멈춥니다. Meta 기본값 40 (최고 속도 = 가속 ÷ 감속 = 초당 3.75m)")]
        public float externalDamping = 40f;

        // 충돌 캡슐 바닥이 식당 바닥 메시에 걸리지 않게 띄우는 높이(m)
        private const float CapsuleFloorClearance = 0.05f;
        private const int EscapeProbeDirectionCount = 8;
        // 텔레포트 착지 자리에 몸(캡슐)이 안 들어갈 때 비켜 앉힐 최대 거리·간격(m)과 둘러볼 방향 수
        private const float TeleportNudgeMaxDistance = 0.5f;
        private const float TeleportNudgeStep = 0.1f;
        private const int TeleportNudgeDirectionCount = 16;
        // 비켜 앉힐 자리 아래에 바닥이 있는지 볼 때 위아래로 살피는 높이(m)
        private const float TeleportFloorProbeHeight = 0.5f;
        private readonly Collider[] guestPushBuffer = new Collider[16];
        private readonly Collider[] escapeProbeBuffer = new Collider[32];
        private readonly RaycastHit[] teleportPathHits = new RaycastHit[16];
        private readonly List<Collider> escapeBlockingGuests = new List<Collider>();
        private readonly List<Collider> escapeIgnoredGuests = new List<Collider>();
        private float stuckTimer;
        private Vector3 stuckAnchorPosition;

        private Transform xrTrackingSpace;
        private float xrTrackingSpaceOriginalLocalY;

        /// <summary>
        /// 남자 손님 모델(Pop System Man_ 프리팹, 키 1.84m)의 눈높이(m, 손님 크기 1 기준). 모델에 눈 뼈가 없어
        /// 키 × 눈높이 비율 0.933(성인 평균)으로 잡았습니다(2026-11-28).
        /// </summary>
        public const float MaleGuestModelEyeHeight = 1.72f;
        // 시작할 때 자동으로 맞추기 전에, 머리 높이가 이 값(m)보다 높게 이 시간(초) 동안 계속 들어와야 합니다.
        // 헤드셋이 머리 위치를 잡기 전에는 높이가 0이라 그때 재면 틀립니다.
        private const float AutoAlignMinHeadHeight = 0.5f;
        private const float AutoAlignStableSeconds = 0.5f;
        private bool eyeHeightAligned;
        private float alignedXrExtraHeight;
        private float autoAlignTimer;

        private CharacterController characterController;
        private float locomotionRootY;
        private bool snapArmed = true;

        // Meta Interaction SDK 이동 입력(IsdkLocomotionBridge 가 넣어 줌). 켜져 있으면 XR 스틱을 직접 읽지 않습니다.
        private bool externalInputActive;
        private Vector3 externalInputSum;
        private int externalInputSumFrame = -1;
        private Vector3 externalInputReady;
        private bool externalInputHasReady;
        private Vector3 externalVelocity;

        private void Awake()
        {
            locomotionRootY = transform.position.y;
            characterController = GetComponent<CharacterController>();
            if (characterController == null)
            {
                characterController = gameObject.AddComponent<CharacterController>();
            }
            characterController.radius = 0.3f;
            characterController.stepOffset = 0.18f;
            characterController.skinWidth = 0.04f;
            characterController.slopeLimit = 45f;
        }

        /// <summary>
        /// 게임 시작 시 이동 기준 카메라를 설정하고
        /// 카메라 높이를 적용
        ///
        /// xrCamera가 Inspector에서 연결되지 않은 경우
        /// Main Camera를 자동으로 사용함
        /// </summary>
        private void Start()
        {
            if (xrCamera == null && Camera.main != null)
            {
                xrCamera = Camera.main.transform;
            }

            // 카메라의 부모가 리그 자신이 아닐 때만(예: OVR TrackingSpace) 바닥 맞춤에 사용합니다.
            if (xrCamera != null && xrCamera.parent != null && xrCamera.parent != transform)
            {
                xrTrackingSpace = xrCamera.parent;
                xrTrackingSpaceOriginalLocalY = xrTrackingSpace.localPosition.y;
            }

            // 플레이어를 따라다니는 몸 모델의 CharacterController에 자기 자신이 걸리지 않게 합니다.
            foreach (CharacterController other in FindObjectsByType<CharacterController>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (other != characterController)
                {
                    Physics.IgnoreCollision(characterController, other, true);
                }
            }

            ApplyXrFloorOffset();
            ApplyCameraHeight();

            // Meta Interaction SDK 리그가 있으면 그 이동 입력(스틱, 텔레포트, 손 제스처)을 이 컴포넌트로 받습니다.
            IsdkLocomotionBridge.AttachTo(this);
        }

        /// <summary>
        /// 매 프레임 키보드와 XR 컨트롤러 입력을 확인하여
        /// 플레이어를 카메라 기준 방향으로 이동시킴
        ///
        /// isInteractivePhase가 false이면
        /// 이동 입력을 처리하지 않음
        /// </summary>
        private void Update()
        {
            // XR은 씬 로드 몇 프레임 뒤에 켜지므로, 이동 가능 단계와 상관없이 매 프레임 확인합니다.
            AutoAlignEyeHeightOnce();
            ApplyXrFloorOffset();

            // 조이스틱으로 실제 이동할 때만 갱신하면, 가만히 서서 고개를 숙이거나
            // 몸을 기울여 테이블/주방 쪽으로 다가가는 실제 VR 머리 움직임에는
            // 충돌 캡슐이 못 따라가서 그 부분만 충돌이 안 되는 것처럼 보입니다.
            // 이동 여부와 상관없이 매 프레임 카메라 위치에 맞춰 갱신합니다.
            RefreshCharacterController();

            // 이동할 수 없는 단계에서도 손님이 지나가면 밀려나야 합니다.
            PushAwayFromMovingGuests();

            // 이동할 수 없는 단계에서도 멀어진 손님과의 충돌은 다시 켜야 합니다.
            RestoreEscapedGuestCollisions();

            // PC(마우스) 테스트: 오른쪽 버튼을 누른 채 끌면 시점을 돌립니다. 헤드셋을 쓰면 동작하지 않습니다.
            UpdateDesktopMouseLook();

            if (!isInteractivePhase)
            {
                stuckTimer = 0f;
                externalVelocity = Vector3.zero;
                externalInputHasReady = false;
                return;
            }

            ApplyCameraHeight();

            float h = 0f;
            float v = 0f;
            float turn = 0f;

#if ENABLE_LEGACY_INPUT_MANAGER
            // 기존 Input Manager의 키보드 입력 처리
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;

            // VR의 왼쪽 스틱 회전에 대응하는 키보드 회전(Q/E)입니다.
            // 이게 없으면 카메라 방향이 고정된 채로 A/D로만 미끄러지듯
            // 이동하게 되어, VR처럼 자유롭게 방향을 바꿀 수 없습니다.
            if (Input.GetKey(KeyCode.E)) turn += 1f;
            if (Input.GetKey(KeyCode.Q)) turn -= 1f;
#endif

#if ENABLE_INPUT_SYSTEM
            // New Input System의 키보드 입력 처리
            var keyboard = Keyboard.current;

            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) v += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) v -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) h += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) h -= 1f;

                // VR의 왼쪽 스틱 회전에 대응하는 키보드 회전(Q/E)입니다.
                if (keyboard.eKey.isPressed) turn += 1f;
                if (keyboard.qKey.isPressed) turn -= 1f;
            }

            // 오른쪽 스틱은 이동, 왼쪽 스틱 좌우는 회전에 사용합니다.
            // (Meta 이동 입력을 받는 중이면 스틱은 Meta 쪽이 맡으므로 읽지 않습니다.)
            var rightHand = UnityEngine.InputSystem.XR.XRController.rightHand;

            if (!externalInputActive && rightHand != null)
            {
                Vector2 moveInput =
                    rightHand.TryGetChildControl<Vector2Control>("primary2DAxis")?.ReadValue()
                    ?? Vector2.zero;

                h += moveInput.x;
                v += moveInput.y;
            }
#endif

            // OpenXR/Quest 장치는 Input System의 XRController 정적 참조가
            // 생성되지 않는 경우가 있으므로 XR InputDevice도 직접 읽습니다.
            UnityEngine.XR.InputDevice rightDevice =
                InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (
                !externalInputActive &&
                Mathf.Abs(h) <= stickDeadzone &&
                Mathf.Abs(v) <= stickDeadzone &&
                rightDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxis,
                    out Vector2 rightAxis
                )
            )
            {
                h = rightAxis.x;
                v = rightAxis.y;
            }

            UnityEngine.XR.InputDevice leftDevice =
                InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (!externalInputActive && leftDevice.TryGetFeatureValue(
                UnityEngine.XR.CommonUsages.primary2DAxis,
                out Vector2 leftAxis
            ))
            {
                turn = Mathf.Abs(leftAxis.x) > stickDeadzone ? leftAxis.x : 0f;
            }

            if (Mathf.Abs(h) <= stickDeadzone) h = 0f;
            if (Mathf.Abs(v) <= stickDeadzone) v = 0f;

            // 입력이 일정 크기 이상일 때만 이동 처리
            bool hasMoveInput = Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f;
            if (hasMoveInput)
            {
                Transform cameraRef = xrCamera != null ? xrCamera : transform;

                Vector3 forward = cameraRef.forward;
                Vector3 right = cameraRef.right;

                // 위아래 방향을 제외하고 바닥 평면에서만 이동
                forward.y = 0f;
                right.y = 0f;

                forward.Normalize();
                right.Normalize();

                // 카메라 전방 및 오른쪽 방향을 조합하여 이동 방향 계산
                Vector3 moveDir = forward * v + right * h;

                // 대각선 이동 속도가 더 빨라지는 현상 방지
                if (moveDir.magnitude > 1f)
                {
                    moveDir.Normalize();
                }

                MovePlayer(moveDir * moveSpeed * Time.deltaTime);
            }

            // 헤드셋: Meta 이동 입력(스틱)을 Meta 와 같은 가속·감속으로 움직입니다.
            bool externalMoving = ApplyExternalVelocity(Time.deltaTime);

            UpdateStuckEscape(hasMoveInput || externalMoving);

            if (turnMode == TurnMode.Snap)
            {
                // 스틱(또는 Q/E)을 한 번 밀면 정해진 각도만큼만 돌고, 스틱을 되돌려야 다시 돕니다.
                float magnitude = Mathf.Abs(turn);
                if (snapArmed && magnitude >= snapStickThreshold)
                {
                    RotatePlayer(Mathf.Sign(turn) * snapTurnAngle);
                    snapArmed = false;
                }
                else if (magnitude <= snapResetThreshold)
                {
                    snapArmed = true;
                }
            }
            else if (Mathf.Abs(turn) > 0f)
            {
                RotatePlayer(turn * turnSpeed * Time.deltaTime);
            }
        }

        // ───────────── Meta Interaction SDK 이동 입력 (IsdkLocomotionBridge 가 부름) ─────────────

        /// <summary>
        /// 헤드셋에서 Meta 이동 입력을 받기 시작하면 켭니다. 켜져 있는 동안 XR 스틱은 이 컴포넌트가 직접 읽지 않고
        /// Meta 쪽(스틱 이동, 스냅 회전, 텔레포트, 손 제스처)이 보낸 신호로만 움직입니다. 키보드 입력은 그대로입니다.
        /// </summary>
        public void SetExternalInputActive(bool active)
        {
            externalInputActive = active;
            if (!active)
            {
                externalVelocity = Vector3.zero;
                externalInputHasReady = false;
            }
        }

        /// <summary>Meta 스틱 이동 입력(월드 방향, 크기 0~1). 같은 프레임에 여러 손이 보내면 더합니다.</summary>
        public void AddExternalVelocityInput(Vector3 input)
        {
            if (externalInputSumFrame != Time.frameCount)
            {
                externalInputSum = Vector3.zero;
                externalInputSumFrame = Time.frameCount;
            }

            externalInputSum += input;
            externalInputReady = externalInputSum;
            externalInputHasReady = true;
        }

        /// <summary>
        /// Meta 텔레포트: 머리가 목표 지점(바닥) 바로 위에 오도록 리그를 옮깁니다. 리그 높이(바닥 맞춤)는 그대로 둡니다.
        /// 목표 자리가 벽·테이블에 너무 붙어 몸이 안 들어가면, 벽을 넘지 않는 50cm 안에서 가장 가까운 빈자리로 옮깁니다.
        /// (Meta 착지 표시는 바닥만 보고 "가능"을 띄우므로, 그대로 거절하면 표시와 달리 아무 일도 안 일어납니다.)
        /// 그 안에도 빈자리가 없으면 옮기지 않고 false 를 돌려줍니다. 손님은 비켜 가므로 장애물로 보지 않습니다.
        /// </summary>
        public bool TryTeleportFeetTo(Vector3 target)
        {
            if (!isInteractivePhase) return false;

            Vector3 head = xrCamera != null ? xrCamera.position : transform.position;
            if (!TryFindTeleportSpot(target, head, out Vector3 spot)) return false;

            Vector3 offset = spot - head;
            offset.y = 0f;

            bool controllerEnabled = characterController != null && characterController.enabled;
            if (controllerEnabled) characterController.enabled = false;

            Vector3 position = transform.position + offset;
            position.y = locomotionRootY;
            transform.position = position;

            if (controllerEnabled) characterController.enabled = true;

            externalVelocity = Vector3.zero;
            stuckTimer = 0f;

            // 쟁반은 손 움직임의 가속도로 음식이 쏟아지는지 계산하므로, 순간 이동을 급가속으로 읽지 않게 알립니다.
            ServingTray.NotifyTeleport();
            return true;
        }

        /// <summary>Meta 손 제스처 한 걸음 이동처럼 정해진 만큼 옮깁니다. 벽·테이블 충돌은 지킵니다.</summary>
        public void MoveRelative(Vector3 offset)
        {
            if (!isInteractivePhase) return;

            offset.y = 0f;
            externalVelocity = Vector3.zero;
            MovePlayer(offset);
        }

        /// <summary>Meta 스냅·부드러운 회전: 머리를 중심으로 돕니다.</summary>
        public void RotateYaw(float degrees)
        {
            if (!isInteractivePhase || Mathf.Approximately(degrees, 0f)) return;
            RotatePlayer(degrees);
        }

        /// <summary>Meta 와 같은 가속·감속 계산으로 스틱 이동을 적용합니다. 이번 프레임에 스틱 입력이 있었으면 true.</summary>
        private bool ApplyExternalVelocity(float dt)
        {
            Vector3 input = externalInputHasReady ? externalInputReady : Vector3.zero;
            externalInputHasReady = false;

            if (!externalInputActive)
            {
                externalVelocity = Vector3.zero;
                return false;
            }

            input.y = 0f;
            if (input.sqrMagnitude > 1f) input.Normalize();

            externalVelocity += input * externalAcceleration * dt;
            externalVelocity *= 1f / (1f + externalDamping * dt);
            externalVelocity.y = 0f;

            // 초당 2cm 이하면 멈춘 것으로 봅니다.
            if (externalVelocity.sqrMagnitude < 0.0004f)
            {
                externalVelocity = Vector3.zero;
                return false;
            }

            MovePlayer(externalVelocity * dt);
            return input.sqrMagnitude > 0.01f;
        }

        /// <summary>
        /// 텔레포트 목표 자리에 몸이 들어가면 그대로, 안 들어가면 가까운 빈자리를 찾습니다.
        /// 목표에서 지금 머리 쪽 방향부터 둘러봐서, 테이블 건너편보다 다가온 쪽에 앉힙니다.
        /// </summary>
        private bool TryFindTeleportSpot(Vector3 target, Vector3 head, out Vector3 spot)
        {
            spot = target;
            if (IsTeleportSpotFree(target, head.y)) return true;

            int floorLayer = LayerMask.NameToLayer(IsdkLocomotionBridge.TeleportFloorLayerName);
            if (floorLayer < 0) return false;
            int floorMask = 1 << floorLayer;

            Vector3 towardHead = head - target;
            towardHead.y = 0f;
            Vector3 baseDirection = towardHead.sqrMagnitude > 0.0001f ? towardHead.normalized : Vector3.forward;
            float angleStep = 360f / TeleportNudgeDirectionCount;
            int ringCount = Mathf.RoundToInt(TeleportNudgeMaxDistance / TeleportNudgeStep);

            for (int ring = 1; ring <= ringCount; ring++)
            {
                float distance = ring * TeleportNudgeStep;

                // 0, +1, -1, +2, -2 … 순서로 머리 쪽 방향에 가까운 방향부터 봅니다.
                for (int i = 0; i < TeleportNudgeDirectionCount; i++)
                {
                    int turn = (i + 1) / 2;
                    float angle = (i % 2 == 1 ? turn : -turn) * angleStep;
                    Vector3 probe = target + Quaternion.Euler(0f, angle, 0f) * baseDirection * distance;

                    // 같은 식당 바닥 위인지 확인하고 그 높이에 맞춥니다(벽 밖·계단 위 제외).
                    if (!Physics.Raycast(
                            probe + Vector3.up * TeleportFloorProbeHeight,
                            Vector3.down,
                            out RaycastHit floorHit,
                            TeleportFloorProbeHeight * 2f,
                            floorMask,
                            QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    if (!IsTeleportPathClear(target, floorHit.point)) continue;
                    if (!IsTeleportSpotFree(floorHit.point, head.y)) continue;

                    spot = floorHit.point;
                    return true;
                }
            }

            return false;
        }

        /// <summary>비켜 앉힐 때 목표에서 그 자리까지 벽·문을 넘지 않는지 몸 아래쪽 높이에서 확인합니다(손님·자기 몸 제외).</summary>
        private bool IsTeleportPathClear(Vector3 from, Vector3 to)
        {
            GetTeleportCapsuleSize(out float radius, out float step);
            Vector3 start = from + Vector3.up * (step + radius);
            Vector3 delta = to + Vector3.up * (step + radius) - start;
            float length = delta.magnitude;
            if (length < 0.0001f) return true;

            int count = Physics.RaycastNonAlloc(
                start,
                delta / length,
                teleportPathHits,
                length,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider hit = teleportPathHits[i].collider;
                if (!BlocksPlayer(hit)) continue;
                if (hit.GetComponentInParent<TestGuest>() != null) continue;
                return false;
            }

            return true;
        }

        private void GetTeleportCapsuleSize(out float radius, out float step)
        {
            Vector3 lossy = transform.lossyScale;
            radius = characterController != null
                ? characterController.radius * Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z))
                : 0.3f;
            step = characterController != null ? characterController.stepOffset : 0.18f;
        }

        /// <summary>텔레포트 목표 자리에 플레이어 캡슐이 들어갈 수 있는지 확인합니다(바닥·손님·자기 자신 제외).</summary>
        private bool IsTeleportSpotFree(Vector3 floorPoint, float headY)
        {
            GetTeleportCapsuleSize(out float radius, out float step);

            Vector3 bottom = floorPoint + Vector3.up * (step + radius);
            Vector3 top = new Vector3(floorPoint.x, Mathf.Max(bottom.y, headY - radius), floorPoint.z);

            int count = Physics.OverlapCapsuleNonAlloc(
                bottom,
                top,
                radius,
                escapeProbeBuffer,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider hit = escapeProbeBuffer[i];
                if (!BlocksPlayer(hit)) continue;
                if (hit.GetComponentInParent<TestGuest>() != null) continue;
                return false;
            }

            return true;
        }

        private void MovePlayer(Vector3 movement)
        {
            // VR 식당은 평면 이동 씬입니다. 바닥 MeshCollider가 누락되거나
            // 한 프레임 늦게 생성돼도 XR Origin이 지하로 내려가지 않게 합니다.
            movement.y = 0f;

            if (characterController != null && characterController.enabled)
            {
                characterController.Move(movement);

                Vector3 groundedPosition = transform.position;
                groundedPosition.y = locomotionRootY;
                transform.position = groundedPosition;
                return;
            }

            transform.position += movement;

            Vector3 flatPosition = transform.position;
            flatPosition.y = locomotionRootY;
            transform.position = flatPosition;
        }

        [Header("PC 마우스 시점 회전")]
        [Tooltip("오른쪽 버튼을 누른 채 마우스를 1픽셀 움직일 때 도는 각도(도)")]
        public float mouseLookSensitivity = 0.15f;

        [Tooltip("위아래로 볼 수 있는 최대 각도(도)")]
        [Range(10f, 89f)] public float mouseLookMaxPitch = 80f;

        private float desktopPitch;

        /// <summary>
        /// 헤드셋 없이 PC 로 테스트할 때, 마우스 오른쪽 버튼을 누른 채 끌면 좌우(몸 전체)·위아래(카메라)로 시점을 돌립니다.
        /// </summary>
        private void UpdateDesktopMouseLook()
        {
            if (XRSettings.isDeviceActive) return;

            bool rightHeld = false;
            Vector2 delta = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                rightHeld = mouse.rightButton.isPressed;
                delta = mouse.delta.ReadValue();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            rightHeld = Input.GetMouseButton(1);
            delta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
#endif
            if (!rightHeld || delta.sqrMagnitude < 0.0001f) return;

            RotatePlayer(delta.x * mouseLookSensitivity);

            Transform pitchTarget = xrTrackingSpace != null ? xrTrackingSpace : xrCamera;
            if (pitchTarget == null || pitchTarget == transform) return;

            desktopPitch = Mathf.Clamp(desktopPitch - delta.y * mouseLookSensitivity,
                -mouseLookMaxPitch, mouseLookMaxPitch);
            pitchTarget.localRotation = Quaternion.Euler(desktopPitch, 0f, 0f);
        }

        private void RotatePlayer(float degrees)
        {
            Vector3 pivot = xrCamera != null ? xrCamera.position : transform.position;
            transform.RotateAround(pivot, Vector3.up, degrees);
        }

        /// <summary>
        /// XR 실행 중: TrackingSpace를 (식당 바닥 - 리그 높이)만큼 내려,
        /// FloorLevel 트래킹의 바닥이 식당 바닥과 같아지게 합니다.
        /// PC 모드: TrackingSpace를 식당 바닥 + cameraHeight 위치로 옮깁니다.
        /// Meta 리그가 카메라 위치를 되돌려도 Quest Link 연결 여부와 상관없이 같은 눈높이가 됩니다.
        /// </summary>
        private void ApplyXrFloorOffset()
        {
            if (xrTrackingSpace == null) return;

            float scaleY = Mathf.Approximately(transform.lossyScale.y, 0f) ? 1f : transform.lossyScale.y;
            bool xrActive = XRSettings.isDeviceActive;
            bool shouldApply = xrActive ? alignXrFloor : applyCameraHeight;
            float xrHeight = eyeHeightAligned ? alignedXrExtraHeight : xrExtraHeight;
            float heightFromFloor = xrActive ? xrHeight : cameraHeight;

            Vector3 local = xrTrackingSpace.localPosition;
            local.y = shouldApply
                ? (xrFloorWorldY + heightFromFloor - transform.position.y) / scaleY
                : xrTrackingSpaceOriginalLocalY;
            xrTrackingSpace.localPosition = local;
        }

        /// <summary>
        /// XR 눈높이를 지금 자세 그대로 남자 손님 눈높이(avatarEyeHeight)에 맞춥니다(2026-11-28).
        /// 누르는 순간의 실제 머리 높이를 재서 그만큼만 올리거나 내리므로, 앉든 서든, 키가 크든 작든,
        /// 헤드셋이 바닥을 잘못 잡았든 손님과 같은 눈높이가 됩니다. 그 뒤 숙이거나 일어나는 움직임은 그대로 따라갑니다.
        /// 시작할 때 한 번 자동으로 부르고, 설정 창 '다시 맞추기' 버튼도 이것을 부릅니다.
        /// </summary>
        /// <returns>XR 이 아니거나 머리 위치를 아직 못 잡아 맞추지 못했으면 false</returns>
        public bool AlignEyeHeight()
        {
            if (!XRSettings.isDeviceActive || xrCamera == null || xrTrackingSpace == null) return false;

            float headHeight = RealHeadHeight();
            if (headHeight <= 0.05f) return false;

            alignedXrExtraHeight = avatarEyeHeight - headHeight;
            eyeHeightAligned = true;
            ApplyXrFloorOffset();
            return true;
        }

        /// <summary>헤드셋이 머리 위치를 잡으면(높이가 0.5초 동안 계속 들어오면) 한 번만 자동으로 눈높이를 맞춥니다.</summary>
        private void AutoAlignEyeHeightOnce()
        {
            if (eyeHeightAligned || !XRSettings.isDeviceActive || xrCamera == null || xrTrackingSpace == null) return;

            if (RealHeadHeight() < AutoAlignMinHeadHeight)
            {
                autoAlignTimer = 0f;
                return;
            }

            // 시뮬레이션은 시간을 압축하므로 실제 시간으로 잽니다.
            autoAlignTimer += Time.unscaledDeltaTime;
            if (autoAlignTimer >= AutoAlignStableSeconds) AlignEyeHeight();
        }

        /// <summary>헤드셋이 알려 주는 실제 머리 높이(m). 바닥 기준 추적이라 TrackingSpace 안 카메라 높이가 곧 머리 높이입니다.</summary>
        private float RealHeadHeight()
        {
            return xrCamera.localPosition.y * xrTrackingSpace.lossyScale.y;
        }

        private void RefreshCharacterController()
        {
            if (characterController == null || xrCamera == null) return;

            // 리그 높이가 아니라 식당 바닥부터 머리까지를 캡슐로 잡습니다.
            // 리그 기준으로 잡으면 캡슐이 손님 머리 위에 떠서 충돌하지 않습니다.
            Vector3 localCamera = transform.InverseTransformPoint(xrCamera.position);
            float scaleY = Mathf.Approximately(transform.lossyScale.y, 0f) ? 1f : transform.lossyScale.y;
            float floorLocalY = (xrFloorWorldY + CapsuleFloorClearance - transform.position.y) / scaleY;
            float height = Mathf.Max(1f, localCamera.y - floorLocalY);
            characterController.height = height;
            characterController.center = new Vector3(
                localCamera.x,
                floorLocalY + height * 0.5f,
                localCamera.z
            );
        }

        /// <summary>
        /// 손님이 우선이므로, 걷고 있는 손님이 가까이 오면 플레이어를 옆으로 밀어냅니다.
        /// CharacterController.Move를 쓰기 때문에 벽을 뚫고 밀리지는 않습니다.
        /// </summary>
        private void PushAwayFromMovingGuests()
        {
            if (characterController == null || !characterController.enabled) return;

            Vector3 playerCenter = transform.TransformPoint(characterController.center);
            Vector3 lossy = transform.lossyScale;
            float playerRadius = characterController.radius *
                                 Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));

            int count = Physics.OverlapSphereNonAlloc(
                playerCenter,
                playerRadius + 1f,
                guestPushBuffer,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            Vector3 push = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider hit = guestPushBuffer[i];
                if (hit == null) continue;

                TestGuest guest = hit.GetComponentInParent<TestGuest>();
                if (guest == null || !guest.isMoving) continue;

                // 손님 한 명을 두 번 계산하지 않도록 몸통 캡슐만 사용합니다.
                CapsuleCollider capsule = guest.GetComponent<CapsuleCollider>();
                if (capsule == null || hit != capsule) continue;

                Vector3 guestScale = guest.transform.lossyScale;
                float guestRadius = capsule.radius *
                                    Mathf.Max(Mathf.Abs(guestScale.x), Mathf.Abs(guestScale.z));

                Vector3 away = playerCenter - capsule.bounds.center;
                away.y = 0f;
                float distance = away.magnitude;
                if (distance < 0.001f)
                {
                    away = -guest.transform.forward;
                    away.y = 0f;
                    distance = 0f;
                }

                float overlap = playerRadius + guestRadius + guestPushPadding - distance;
                if (overlap <= 0f) continue;

                push += away.normalized * overlap;
            }

            if (push.sqrMagnitude < 0.000001f) return;

            characterController.Move(Vector3.ClampMagnitude(push, maxGuestPushPerFrame));

            Vector3 grounded = transform.position;
            grounded.y = locomotionRootY;
            transform.position = grounded;
        }

        /// <summary>
        /// 이동 입력을 넣는데도 제자리에 머물면 사방이 막혔는지 주기적으로 검사합니다.
        /// </summary>
        private void UpdateStuckEscape(bool hasMoveInput)
        {
            if (!hasMoveInput ||
                characterController == null ||
                !characterController.enabled ||
                escapeIgnoredGuests.Count > 0)
            {
                stuckTimer = 0f;
                return;
            }

            Vector3 current = transform.position;
            current.y = 0f;

            if (stuckTimer <= 0f)
            {
                stuckAnchorPosition = current;
            }
            else if ((current - stuckAnchorPosition).sqrMagnitude >
                     stuckMoveThreshold * stuckMoveThreshold)
            {
                stuckTimer = 0f;
                return;
            }

            stuckTimer += Time.deltaTime;
            if (stuckTimer < stuckDetectSeconds) return;

            stuckTimer = 0f;
            TryEscapeFromGuests();
        }

        /// <summary>
        /// 8방향 모두 막혔고 막은 것 중에 손님이 있을 때만, 그 손님들과의 충돌을 잠시 끕니다.
        /// 한 방향이라도 비어 있으면 손님 쪽으로 계속 밀어도 통과되지 않습니다.
        /// 벽, 테이블, 정문 차단벽의 충돌은 그대로 유지됩니다.
        /// </summary>
        private void TryEscapeFromGuests()
        {
            GetPlayerCapsule(out Vector3 bottom, out Vector3 top, out float radius);

            // 턱처럼 넘을 수 있는 높이와 바닥은 막힌 것으로 치지 않습니다.
            bottom.y = Mathf.Min(top.y, bottom.y + characterController.stepOffset);

            escapeBlockingGuests.Clear();

            for (int i = 0; i < EscapeProbeDirectionCount; i++)
            {
                float angle = i * 360f / EscapeProbeDirectionCount;
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * escapeProbeDistance;

                int count = Physics.OverlapCapsuleNonAlloc(
                    bottom + offset,
                    top + offset,
                    radius,
                    escapeProbeBuffer,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore);

                bool blocked = false;
                for (int j = 0; j < count; j++)
                {
                    Collider hit = escapeProbeBuffer[j];
                    if (!BlocksPlayer(hit)) continue;

                    blocked = true;

                    if (hit.GetComponentInParent<TestGuest>() != null &&
                        !escapeBlockingGuests.Contains(hit))
                    {
                        escapeBlockingGuests.Add(hit);
                    }
                }

                if (!blocked) return;
            }

            foreach (Collider guestCollider in escapeBlockingGuests)
            {
                Physics.IgnoreCollision(characterController, guestCollider, true);
                escapeIgnoredGuests.Add(guestCollider);
            }
        }

        private bool BlocksPlayer(Collider hit)
        {
            return hit != null &&
                   hit != characterController &&
                   !hit.transform.IsChildOf(transform) &&
                   !Physics.GetIgnoreLayerCollision(gameObject.layer, hit.gameObject.layer) &&
                   !Physics.GetIgnoreCollision(characterController, hit);
        }

        /// <summary>
        /// 통과했던 손님들에게서 모두 떨어지면 충돌을 다시 켭니다.
        /// </summary>
        private void RestoreEscapedGuestCollisions()
        {
            if (escapeIgnoredGuests.Count == 0 || characterController == null) return;

            GetPlayerCapsule(out Vector3 bottom, out Vector3 top, out float radius);

            int count = Physics.OverlapCapsuleNonAlloc(
                bottom,
                top,
                radius + escapeReleasePadding,
                escapeProbeBuffer,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (escapeIgnoredGuests.Contains(escapeProbeBuffer[i])) return;
            }

            foreach (Collider guestCollider in escapeIgnoredGuests)
            {
                if (guestCollider != null)
                {
                    Physics.IgnoreCollision(characterController, guestCollider, false);
                }
            }

            escapeIgnoredGuests.Clear();
        }

        private void GetPlayerCapsule(out Vector3 bottom, out Vector3 top, out float radius)
        {
            Vector3 lossy = transform.lossyScale;
            Vector3 center = transform.TransformPoint(characterController.center);

            radius = characterController.radius *
                     Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));

            float halfHeight = Mathf.Max(
                radius,
                characterController.height * 0.5f * Mathf.Abs(lossy.y));

            bottom = center + Vector3.down * (halfHeight - radius);
            top = center + Vector3.up * (halfHeight - radius);
        }

        /// <summary>
        /// TrackingSpace가 없는 카메라의 PC 눈높이를
        /// 식당 바닥 + cameraHeight로 유지함
        ///
        /// applyCameraHeight가 false이거나
        /// xrCamera가 없으면 적용하지 않음
        /// </summary>
        private void ApplyCameraHeight()
        {
            if (!applyCameraHeight || XRSettings.isDeviceActive) return;
            if (xrCamera == null || xrTrackingSpace != null) return;

#if ENABLE_INPUT_SYSTEM
            // Quest Link/OpenXR 세션 상태가 전환되는 순간에도 추적 카메라의
            // Transform을 수동으로 덮어쓰지 않습니다. 위치와 회전은
            // TrackedPoseDriver가 Before Render 단계까지 갱신합니다.
            var trackedPoseDriver =
                xrCamera.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            if (trackedPoseDriver != null && trackedPoseDriver.enabled)
            {
                return;
            }
#endif

            float scaleY = Mathf.Approximately(transform.lossyScale.y, 0f) ? 1f : transform.lossyScale.y;
            Vector3 pos = xrCamera.localPosition;
            pos.y = (xrFloorWorldY + cameraHeight - transform.position.y) / scaleY;
            xrCamera.localPosition = pos;
        }
    }
}
