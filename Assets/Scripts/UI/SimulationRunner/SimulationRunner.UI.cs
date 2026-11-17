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

        private GameObject earlyStopButtonObject;
        private bool earlyStopTriggered;

        /// <summary>
        /// HMD 시야 오른쪽 아래에 고정된 "그만하기" 버튼을 만듭니다.
        /// 누르면(또는 오른손 컨트롤러 A 버튼을 누르면) 시뮬레이션을 즉시
        /// 중단하고, 그때까지 누적된 데이터만으로 결과 보고서를 만듭니다.
        /// </summary>
        private void CreateEarlyStopButton()
        {
            if (earlyStopButtonObject != null) return;

            earlyStopButtonObject = new GameObject("EarlyStopButton");
            Canvas canvas = earlyStopButtonObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 600;
            earlyStopButtonObject.AddComponent<GraphicRaycaster>();
            earlyStopButtonObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform canvasRect =
                earlyStopButtonObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(180f, 64f);

            // 위저드의 흰 카드 버튼처럼: 밝은 면 + 얇은 테두리, 글자는 잉크색으로 차분하게 둡니다.
            Image image = earlyStopButtonObject.AddComponent<Image>();
            StyleHudCard(image, HudSurface, HudButtonRadius);

            Button button = earlyStopButtonObject.AddComponent<Button>();
            button.targetGraphic = image;
            WizardSkin.TintTransition(button);
            button.onClick.AddListener(HandleEarlyStop);
            button.onClick.AddListener(AudioManager.Instance.PlayButtonClick);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(earlyStopButtonObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text buttonText = textObject.AddComponent<Text>();
            buttonText.font = GetKoreanUIFont();
            buttonText.text = "그만하기 A";
            buttonText.fontSize = 30;
            buttonText.fontStyle = FontStyle.Bold;
            buttonText.color = HudBlue;
            buttonText.alignment = TextAnchor.MiddleCenter;
            buttonText.raycastTarget = false;

            AttachEarlyStopButtonToVrCamera();

            // Meta Interaction SDK 레이·커서로 누릅니다(기존 손 레이·주방 레이는 이 버튼을 건너뜁니다).
            // 바로 아래 "UI 끄기" 버튼과 레이 면이 겹치지 않도록 여백을 줄입니다(HeadLockedUiToggle 참고).
            IsdkCanvasInput.Attach(canvas, StackedHudButtonMargin);
        }

        /// <summary>
        /// 시야 오른쪽 아래에 위아래로 붙어 있는 HUD 버튼("그만하기", "UI 끄기")의 레이 여백(캔버스 단위).
        /// 두 버튼 사이 간격이 약 19라서 양쪽 여백 합이 그보다 작아야 서로의 영역을 침범하지 않습니다.
        /// </summary>
        public const float StackedHudButtonMargin = 8f;

        /// <summary>HMD 시야 오른쪽 아래에 고정합니다.</summary>
        private void AttachEarlyStopButtonToVrCamera()
        {
            if (earlyStopButtonObject == null) return;

            XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(
                FindObjectsInactive.Exclude);
            Camera vrCamera = xrOrigin != null && xrOrigin.Camera != null
                ? xrOrigin.Camera
                : Camera.main;
            if (vrCamera == null) return;

            RectTransform earlyStopButtonRect =
                earlyStopButtonObject.GetComponent<RectTransform>();
            if (earlyStopButtonRect.parent != vrCamera.transform)
            {
                earlyStopButtonRect.SetParent(vrCamera.transform, false);
            }

            earlyStopButtonRect.localPosition = new Vector3(0.44f + KitchenEdgeOffset(), -0.35f, 1.25f);
            earlyStopButtonRect.localRotation = Quaternion.identity;
            earlyStopButtonRect.localScale = Vector3.one * 0.00135f;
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
        /// 오른손 컨트롤러의 A 버튼(primaryButton)을 눌렀다 뗀 순간을 감지해
        /// 레이로 UI 버튼을 조준하지 않아도 시뮬레이션을 그만할 수 있게 합니다.
        /// </summary>
        private void UpdateEarlyStopInput()
        {
            UnityEngine.XR.InputDevice rightDevice =
                UnityEngine.XR.InputDevices.GetDeviceAtXRNode(
                    UnityEngine.XR.XRNode.RightHand);

            bool isPressed =
                rightDevice.isValid &&
                rightDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primaryButton,
                    out bool pressed) &&
                pressed;

            if (isPressed && !earlyStopButtonWasPressed)
            {
                HandleEarlyStop();
            }

            earlyStopButtonWasPressed = isPressed;
        }
    }
}
