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
        public float cameraHeight = 0.413f;

        private CharacterController characterController;
        private float locomotionRootY;
        private bool snapArmed = true;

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

            ApplyCameraHeight();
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
            if (!isInteractivePhase) return;

            ApplyCameraHeight();

            // 조이스틱으로 실제 이동할 때만 갱신하면, 가만히 서서 고개를 숙이거나
            // 몸을 기울여 테이블/주방 쪽으로 다가가는 실제 VR 머리 움직임에는
            // 충돌 캡슐이 못 따라가서 그 부분만 충돌이 안 되는 것처럼 보입니다.
            // 이동 여부와 상관없이 매 프레임 카메라 위치에 맞춰 갱신합니다.
            RefreshCharacterController();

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
            var rightHand = UnityEngine.InputSystem.XR.XRController.rightHand;

            if (rightHand != null)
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
            if (leftDevice.TryGetFeatureValue(
                UnityEngine.XR.CommonUsages.primary2DAxis,
                out Vector2 leftAxis
            ))
            {
                turn = Mathf.Abs(leftAxis.x) > stickDeadzone ? leftAxis.x : 0f;
            }

            if (Mathf.Abs(h) <= stickDeadzone) h = 0f;
            if (Mathf.Abs(v) <= stickDeadzone) v = 0f;

            // 입력이 일정 크기 이상일 때만 이동 처리
            if (Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f)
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

        private void RotatePlayer(float degrees)
        {
            Vector3 pivot = xrCamera != null ? xrCamera.position : transform.position;
            transform.RotateAround(pivot, Vector3.up, degrees);
        }

        private void RefreshCharacterController()
        {
            if (characterController == null || xrCamera == null) return;

            Vector3 localCamera = transform.InverseTransformPoint(xrCamera.position);
            float height = Mathf.Max(1f, localCamera.y);
            characterController.height = height;
            characterController.center = new Vector3(
                localCamera.x,
                height * 0.5f,
                localCamera.z
            );
        }

        /// <summary>
        /// XR 카메라의 로컬 Y 위치를
        /// cameraHeight 값으로 유지함
        ///
        /// applyCameraHeight가 false이거나
        /// xrCamera가 없으면 적용하지 않음
        /// </summary>
        private void ApplyCameraHeight()
        {
            if (!applyCameraHeight || XRSettings.isDeviceActive) return;
            if (xrCamera == null) return;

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

            Vector3 pos = xrCamera.localPosition;
            pos.y = cameraHeight;
            xrCamera.localPosition = pos;
        }
    }
}
