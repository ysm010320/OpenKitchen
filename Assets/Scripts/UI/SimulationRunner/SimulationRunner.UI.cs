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

        private GameObject simulationQuitButtonObject;

        /// <summary>
        /// HMD 시야 오른쪽 위에 고정된 "종료" 버튼을 만듭니다.
        /// 컨트롤러 검지 트리거로 조준해 누르는 다른 월드 스페이스 버튼들과
        /// 동일하게 TrackedDeviceGraphicRaycaster로 클릭을 받습니다.
        /// </summary>
        private void CreateSimulationQuitButton()
        {
            if (simulationQuitButtonObject != null) return;

            simulationQuitButtonObject = new GameObject("SimulationQuitButton");
            Canvas canvas = simulationQuitButtonObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 600;
            simulationQuitButtonObject.AddComponent<GraphicRaycaster>();
            simulationQuitButtonObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform canvasRect =
                simulationQuitButtonObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(180f, 64f);

            Image image = simulationQuitButtonObject.AddComponent<Image>();
            image.color = new Color(0.82f, 0.16f, 0.16f, 0.95f);

            Button button = simulationQuitButtonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(HandleSimulationQuit);
            button.onClick.AddListener(AudioManager.Instance.PlayButtonClick);

            Outline outline = simulationQuitButtonObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.4f, 0.04f, 0.04f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(simulationQuitButtonObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textObject.AddComponent<Text>();
            text.font = GetKoreanUIFont();
            text.text = "종료";
            text.fontSize = 36;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;

            AttachQuitButtonToVrCamera();
        }

        /// <summary>운영 현황 대시보드와 같은 방식으로 HMD 시야 오른쪽 위에 고정합니다.</summary>
        private void AttachQuitButtonToVrCamera()
        {
            if (simulationQuitButtonObject == null) return;

            XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(
                FindObjectsInactive.Exclude);
            Camera vrCamera = xrOrigin != null && xrOrigin.Camera != null
                ? xrOrigin.Camera
                : Camera.main;
            if (vrCamera == null) return;

            RectTransform quitButtonRect =
                simulationQuitButtonObject.GetComponent<RectTransform>();
            if (quitButtonRect.parent != vrCamera.transform)
            {
                quitButtonRect.SetParent(vrCamera.transform, false);
            }

            quitButtonRect.localPosition = new Vector3(0.44f, 0.31f, 1.25f);
            quitButtonRect.localRotation = Quaternion.identity;
            quitButtonRect.localScale = Vector3.one * 0.00135f;
        }

        /// <summary>
        /// 시뮬레이션을 중단하고 메인 메뉴로 돌아갑니다.
        /// 다음에 "이어서 진행"으로 다시 들어올 수 있도록 중단 여부를 기록합니다.
        /// </summary>
        private void HandleSimulationQuit()
        {
            Debug.Log("[SimulationRunner] 종료 버튼 클릭 - 메인 메뉴로 이동합니다.");

            PlayerPrefs.SetInt("SimulationWasPaused", 1);
            PlayerPrefs.Save();

            SceneManager.LoadScene("MainMenu");
        }

        private GameObject chefViewButtonObject;
        private Text chefViewButtonText;
        private PlayerLocomotion chefViewLocomotion;

        /// <summary>
        /// HMD 시야 오른쪽 아래에 고정된 "주방장 시점" 토글 버튼을 만듭니다.
        /// 누르면 컨트롤러 스틱 이동을 끄고, 물리적으로 걷는 것만으로
        /// (헤드셋 룸스케일 트래킹 1:1) 이동하게 됩니다. 바닥 충돌과
        /// 카메라 높이 추적은 평소와 동일하게 유지됩니다.
        /// </summary>
        private void CreateChefViewButton()
        {
            if (chefViewButtonObject != null) return;

            chefViewButtonObject = new GameObject("ChefViewButton");
            Canvas canvas = chefViewButtonObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 600;
            chefViewButtonObject.AddComponent<GraphicRaycaster>();
            chefViewButtonObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform canvasRect =
                chefViewButtonObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(180f, 64f);

            Image image = chefViewButtonObject.AddComponent<Image>();
            image.color = new Color(0.16f, 0.45f, 0.82f, 0.95f);

            Button button = chefViewButtonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(HandleChefViewToggle);
            button.onClick.AddListener(AudioManager.Instance.PlayButtonClick);

            Outline outline = chefViewButtonObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.04f, 0.2f, 0.4f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(chefViewButtonObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            chefViewButtonText = textObject.AddComponent<Text>();
            chefViewButtonText.font = GetKoreanUIFont();
            chefViewButtonText.text = "주방장 시점 A";
            chefViewButtonText.fontSize = 30;
            chefViewButtonText.fontStyle = FontStyle.Bold;
            chefViewButtonText.color = Color.white;
            chefViewButtonText.alignment = TextAnchor.MiddleCenter;
            chefViewButtonText.raycastTarget = false;

            AttachChefViewButtonToVrCamera();
        }

        /// <summary>종료 버튼과 같은 방식으로 HMD 시야 오른쪽 아래에 고정합니다.</summary>
        private void AttachChefViewButtonToVrCamera()
        {
            if (chefViewButtonObject == null) return;

            XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(
                FindObjectsInactive.Exclude);
            Camera vrCamera = xrOrigin != null && xrOrigin.Camera != null
                ? xrOrigin.Camera
                : Camera.main;
            if (vrCamera == null) return;

            RectTransform chefViewButtonRect =
                chefViewButtonObject.GetComponent<RectTransform>();
            if (chefViewButtonRect.parent != vrCamera.transform)
            {
                chefViewButtonRect.SetParent(vrCamera.transform, false);
            }

            chefViewButtonRect.localPosition = new Vector3(0.44f, -0.35f, 1.25f);
            chefViewButtonRect.localRotation = Quaternion.identity;
            chefViewButtonRect.localScale = Vector3.one * 0.00135f;
        }

        /// <summary>
        /// 주방장 시점을 켜고 끕니다. 켜지면 PlayerLocomotion의 컨트롤러
        /// 스틱 이동만 비활성화하고, 바닥 충돌/카메라 높이 추적은 그대로
        /// 두어 물리적으로 걷는 만큼만 맵 안에서 이동하게 합니다.
        /// </summary>
        private void HandleChefViewToggle()
        {
            if (chefViewLocomotion == null)
            {
                XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(
                    FindObjectsInactive.Exclude);
                Transform xrRoot = xrOrigin != null
                    ? xrOrigin.transform
                    : (Camera.main != null ? Camera.main.transform.root : null);

                if (xrRoot != null)
                {
                    chefViewLocomotion = xrRoot.GetComponent<PlayerLocomotion>();
                }
            }

            if (chefViewLocomotion == null) return;

            chefViewLocomotion.controllerLocomotionEnabled =
                !chefViewLocomotion.controllerLocomotionEnabled;

            bool chefViewActive = !chefViewLocomotion.controllerLocomotionEnabled;

            if (chefViewButtonText != null)
            {
                chefViewButtonText.text = chefViewActive ? "시점 복귀 A" : "주방장 시점 A";
            }

            Image buttonImage = chefViewButtonObject != null
                ? chefViewButtonObject.GetComponent<Image>()
                : null;

            if (buttonImage != null)
            {
                buttonImage.color = chefViewActive
                    ? new Color(0.16f, 0.68f, 0.32f, 0.95f)
                    : new Color(0.16f, 0.45f, 0.82f, 0.95f);
            }

            Debug.Log(
                "[SimulationRunner] 주방장 시점 토글: controllerLocomotionEnabled=" +
                chefViewLocomotion.controllerLocomotionEnabled
            );
        }

        private bool chefViewButtonWasPressed;

        /// <summary>
        /// 오른손 컨트롤러의 A 버튼(primaryButton)을 눌렀다 뗀 순간을 감지해
        /// 레이로 UI 버튼을 조준하지 않아도 주방장 시점을 토글할 수 있게 합니다.
        /// </summary>
        private void UpdateChefViewInput()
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

            if (isPressed && !chefViewButtonWasPressed)
            {
                HandleChefViewToggle();
            }

            chefViewButtonWasPressed = isPressed;
        }
    }
}
