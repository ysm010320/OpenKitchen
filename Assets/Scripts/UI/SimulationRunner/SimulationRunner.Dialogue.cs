using System.Collections;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 대화 진행 입력을 담당합니다.
    ///
    /// 주요 기능
    /// - 터치 입력 알림
    /// - 스페이스바 및 마우스 입력 대기
    /// - 대화가 진행될 때까지 코루틴 대기
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 대화 UI가 터치되었음을 기록합니다.
        /// </summary>
        public void NotifyTouch()
        {
            isDialogueTouched = true;
        }

        /// <summary>
        /// 터치, 스페이스바 또는 선택적으로 마우스 클릭이
        /// 입력될 때까지 대화 진행을 대기합니다.
        /// </summary>
        private IEnumerator WaitDialogueAdvance(
            bool allowMouseClick = false
        )
        {
            yield return new WaitForSeconds(0.5f);
            isDialogueTouched = false;

            while (!isDialogueTouched)
            {
                bool next = false;

                if (XRControllerInputBootstrap.WasLeftTriggerPressedThisFrame() ||
                    XRControllerInputBootstrap.TryGetTriggerRayThisFrame(out _))
                {
                    next = true;
                }

#if ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    next = true;
                }

                if (
                    allowMouseClick &&
                    Input.GetMouseButtonDown(0)
                )
                {
                    next = true;
                }
#endif

#if ENABLE_INPUT_SYSTEM
                if (
                    UnityEngine.InputSystem.Keyboard.current != null &&
                    UnityEngine.InputSystem.Keyboard.current
                        .spaceKey.wasPressedThisFrame
                )
                {
                    next = true;
                }

                if (
                    allowMouseClick &&
                    UnityEngine.InputSystem.Mouse.current != null &&
                    UnityEngine.InputSystem.Mouse.current
                        .leftButton.wasPressedThisFrame
                )
                {
                    next = true;
                }
#endif

                if (next)
                {
                    break;
                }

                yield return null;
            }

            isDialogueTouched = false;
        }
    }
}
