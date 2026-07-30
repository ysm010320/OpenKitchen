using UnityEngine;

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

        [Header("이동 가능 여부")]
        public bool isInteractivePhase = false;

        [Header("이동 기준 카메라")]
        public Transform xrCamera;

        [Header("카메라 높이 조절")]
        public bool applyCameraHeight = true;
        public float cameraHeight = 0.59f;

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

            float h = 0f;
            float v = 0f;

#if ENABLE_LEGACY_INPUT_MANAGER
            // 기존 Input Manager의 키보드 입력 처리
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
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
            }

            // XR 왼손 컨트롤러의 기본 2D 스틱 입력 처리
            var leftHand = UnityEngine.InputSystem.XR.XRController.leftHand;

            if (leftHand != null)
            {
                Vector2 moveInput =
                    leftHand.TryGetChildControl<Vector2Control>("primary2DAxis")?.ReadValue()
                    ?? Vector2.zero;

                h += moveInput.x;
                v += moveInput.y;
            }
#endif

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

                transform.position += moveDir * moveSpeed * Time.deltaTime;
            }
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
            if (!applyCameraHeight) return;
            if (xrCamera == null) return;

            Vector3 pos = xrCamera.localPosition;
            pos.y = cameraHeight;
            xrCamera.localPosition = pos;
        }
    }
}