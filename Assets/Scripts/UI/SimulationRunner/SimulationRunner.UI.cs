using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Unity.XR.CoreUtils;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 공통 UI 생성과 표시 기능을 담당
    ///
    /// 주요 기능
    /// - 한글 폰트 생성
    /// - 손님 말풍선 UI 생성
    /// - 주방장 자막 UI 생성
    /// - 자막 표시 및 숨김
    /// - 손님 말풍선이 카메라를 바라보도록 회전
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 시뮬레이션 글자를 게임 글꼴(HiKR ExtraBold, HudWindow.HudFont)의 TMP 로 만듭니다(2026-11-20).
        /// 예전에는 OS 글꼴로 만든 Text 를 매 프레임 TMP 로 덮어 그렸습니다(RefreshSimulationTMPUI, 지움).
        /// </summary>
        private static TextMeshProUGUI CreateSimText(GameObject target, float fontSize, Color color,
            TextAlignmentOptions alignment)
        {
            TextMeshProUGUI text = target.AddComponent<TextMeshProUGUI>();
            text.font = HudWindow.HudFont;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        // 손님 말풍선(CreateGuestSubtitleUI / ShowGuestSubtitle / HideGuestSubtitle)은
        // SimulationRunner.WorldLabels.cs 로 옮겼습니다(2026-11-23, HUD 디자인·가려지지 않음·고정 표시).

        // 시야 앞 안내 자막(CreateSubtitleUI / ShowSubtitle / HideSubtitle)도
        // SimulationRunner.WorldLabels.cs 로 옮겼습니다(2026-11-23, HUD 카드 디자인).

        private bool earlyStopTriggered;
        private WristMenu wristMenu;

        /// <summary>
        /// 손목 설정 창·상태 창 제스처·그만하기 확인 창(WristMenu)을 붙입니다(2026-11-18).
        /// 예전 시야 고정 "그만하기" 버튼은 없애고 설정 창의 종료 버튼과 B 버튼으로 옮겼습니다.
        /// </summary>
        private void CreateWristMenu()
        {
            if (wristMenu != null) return;
            wristMenu = gameObject.AddComponent<WristMenu>();
            wristMenu.Init(this);
        }

        /// <summary>그만하기 확인 창에서 "끝내기"를 누르면 부릅니다.</summary>
        public void RequestEarlyStop()
        {
            HandleEarlyStop();
        }

        /// <summary>
        /// 시뮬레이션을 지금 상태 그대로 중단하고, 그때까지 누적된 주문/메뉴/
        /// 돌발상황 데이터로 결과 보고서를 저장한 뒤 ResultScene으로 이동합니다.
        /// </summary>
        private void HandleEarlyStop()
        {
            if (earlyStopTriggered) return;
            earlyStopTriggered = true;

            Debug.Log("[SimulationRunner] 그만하기 - 현재까지 데이터로 결과 보고서를 만듭니다.");

            SaveSimulationResultReport();
            LoadingScreen.LoadScene("ResultScene", LoadingScreen.Kind.Result);
        }

        private bool earlyStopButtonWasPressed;

        /// <summary>
        /// 오른손 컨트롤러의 B 버튼(secondaryButton)을 눌렀다 뗀 순간 그만하기 확인 창을 엽니다.
        /// (2026-11-18 A → B. A 는 주방 들어가기로 옮김. 바로 끝내지 않고 확인을 거칩니다.)
        /// </summary>
        private void UpdateEarlyStopInput()
        {
            UnityEngine.XR.InputDevice rightDevice =
                UnityEngine.XR.InputDevices.GetDeviceAtXRNode(
                    UnityEngine.XR.XRNode.RightHand);

            bool isPressed =
                rightDevice.isValid &&
                rightDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.secondaryButton,
                    out bool pressed) &&
                pressed;

            if (isPressed && !earlyStopButtonWasPressed && wristMenu != null)
            {
                wristMenu.ToggleStopConfirm();
            }

            earlyStopButtonWasPressed = isPressed;
        }
    }
}
