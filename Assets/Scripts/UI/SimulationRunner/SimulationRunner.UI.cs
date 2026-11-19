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
        /// 운영체제에 설치된 한글 폰트를 생성
        /// 한글 폰트를 찾지 못하면 Unity 기본 폰트를 사용
        /// </summary>
        private Font GetKoreanUIFont()
        {
            Font font = Font.CreateDynamicFontFromOSFont(
                new string[]
                {
                    "Malgun Gothic",
                    "맑은 고딕",
                    "Noto Sans CJK KR",
                    "Noto Sans KR",
                    "Arial Unicode MS"
                },
                50
            );

            if (font == null)
            {
                Debug.LogWarning(
                    "한글 OS 폰트를 찾지 못했습니다."
                );

                font =
                    Resources.GetBuiltinResource<Font>(
                        "LegacyRuntime.ttf"
                    );
            }

            return font;
        }

        /// <summary>
        /// 손님 머리 위에 표시되는 월드 스페이스 대화 UI를 생성
        /// </summary>
        private void CreateGuestSubtitleUI(
            Transform guestTransform
        )
        {
            if (guestCanvasObj != null)
            {
                // 이전 손님에게 붙인 대화창이 남아있으면 먼저 지워서
                // 화면에 여러 개의 말풍선이 동시에 떠 있지 않게 합니다.
                Destroy(guestCanvasObj);
                guestCanvasObj = null;
                guestSubtitleText = null;
            }

            guestCanvasObj =
                new GameObject("GuestSubtitleCanvas");

            guestCanvasObj.transform.SetParent(
                guestTransform,
                false
            );

            guestCanvasObj.transform.localPosition =
                new Vector3(0, guestSubtitleLocalHeight, 0);

            guestCanvasObj.transform.localRotation =
                Quaternion.identity;

            guestCanvasObj.transform.localScale =
                Vector3.one * 0.008f;

            Canvas canvas =
                guestCanvasObj.AddComponent<Canvas>();

            canvas.renderMode =
                RenderMode.WorldSpace;

            // 조리 현황 패널(sortingOrder 120)보다 항상 위에 그려지도록.
            canvas.sortingOrder = 200;

            BoxCollider col =
                guestCanvasObj.AddComponent<BoxCollider>();

            col.isTrigger = true;
            col.size = new Vector3(650f, 220f, 5f);

            TouchAdvanceTrigger trigger =
                guestCanvasObj
                    .AddComponent<TouchAdvanceTrigger>();

            trigger.runner = this;

            GameObject textObj =
                new GameObject("GuestSubtitleText");

            textObj.transform.SetParent(
                guestCanvasObj.transform,
                false
            );

            guestSubtitleText =
                textObj.AddComponent<Text>();

            guestSubtitleText.font =
                GetKoreanUIFont();

            guestSubtitleText.fontSize = guestSubtitleFontSize;
            guestSubtitleText.alignment =
                TextAnchor.MiddleCenter;

            // 문장이 길면 화면 폭을 넘어가 좌우로 잘려 보였던 문제.
            // 고정 폭 안에서 줄바꿈되도록 바꾼다.
            guestSubtitleText.horizontalOverflow =
                HorizontalWrapMode.Wrap;

            guestSubtitleText.verticalOverflow =
                VerticalWrapMode.Overflow;

            guestSubtitleText.color = Color.green;
            guestSubtitleText.supportRichText = true;

            Outline outline =
                textObj.AddComponent<Outline>();

            outline.effectColor = Color.black;
            outline.effectDistance =
                new Vector2(2, -2);

            RectTransform textRect =
                textObj.GetComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta =
                new Vector2(600, 200);

            textRect.anchoredPosition =
                Vector2.zero;

            guestSubtitleText.text = "";
        }

        /// <summary>
        /// 손님 대화 UI에 지정한 문장을 표시
        /// </summary>
        private void ShowGuestSubtitle(string text)
        {
            if (guestSubtitleText != null)
            {
                guestSubtitleText.text = text;
            }
        }

        /// <summary>
        /// 손님 대화 UI의 문장을 제거
        /// </summary>
        private void HideGuestSubtitle()
        {
            if (guestSubtitleText != null)
            {
                guestSubtitleText.text = "";
            }
        }

        /// <summary>
        /// 카메라 앞에 표시되는 주방장 자막 UI를 생성
        /// </summary>
        private void CreateSubtitleUI()
        {
            GameObject canvasObj =
                new GameObject("SubtitleCanvas");

            Canvas canvas =
                canvasObj.AddComponent<Canvas>();

            if (Camera.main != null)
            {
                canvasObj.transform.SetParent(
                    Camera.main.transform,
                    false
                );

                canvasObj.transform.localPosition =
                    new Vector3(0, staffSubtitleLocalHeight, 1.5f);

                canvasObj.transform.localRotation =
                    Quaternion.identity;

                canvasObj.transform.localScale =
                    Vector3.one * 0.002f;

                canvas.renderMode =
                    RenderMode.WorldSpace;

                BoxCollider col =
                    canvasObj.AddComponent<BoxCollider>();

                col.isTrigger = true;
                col.size =
                    new Vector3(800f, 300f, 20f);

                TouchAdvanceTrigger trigger =
                    canvasObj
                        .AddComponent<TouchAdvanceTrigger>();

                trigger.runner = this;
            }
            else
            {
                canvas.renderMode =
                    RenderMode.ScreenSpaceOverlay;
            }

            GameObject textObj =
                new GameObject("SubtitleText");

            textObj.transform.SetParent(
                canvasObj.transform,
                false
            );

            subtitleText =
                textObj.AddComponent<Text>();

            subtitleText.font =
                GetKoreanUIFont();

            subtitleText.fontSize = 32;
            subtitleText.alignment =
                TextAnchor.MiddleCenter;

            subtitleText.horizontalOverflow =
                HorizontalWrapMode.Wrap;

            subtitleText.verticalOverflow =
                VerticalWrapMode.Overflow;

            subtitleText.color = Color.yellow;
            subtitleText.supportRichText = true;

            Outline outline =
                textObj.AddComponent<Outline>();

            outline.effectColor = Color.black;
            outline.effectDistance =
                new Vector2(2, -2);

            RectTransform textRect =
                textObj.GetComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta =
                new Vector2(900, 300);

            textRect.anchoredPosition =
                Vector2.zero;

            subtitleText.text = "";
        }

        /// <summary>
        /// 주방장 자막 UI에 지정한 문장을 표시
        /// </summary>
        private void ShowSubtitle(string text)
        {
            if (subtitleText != null)
            {
                subtitleText.text = text;
            }
        }

        /// <summary>
        /// 주방장 자막 UI의 문장을 제거
        /// </summary>
        private void HideSubtitle()
        {
            if (subtitleText != null)
            {
                subtitleText.text = "";
            }
        }

        /// <summary>
        /// 손님 대화 UI가 항상 카메라 정면을 바라보도록 회전
        /// </summary>
        private void UpdateGuestCanvasRotation()
        {
            if (
                guestCanvasObj != null &&
                Camera.main != null
            )
            {
                guestCanvasObj.transform.LookAt(
                    guestCanvasObj.transform.position +
                    Camera.main.transform.rotation *
                    Vector3.forward,
                    Camera.main.transform.rotation *
                    Vector3.up
                );
            }
        }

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
