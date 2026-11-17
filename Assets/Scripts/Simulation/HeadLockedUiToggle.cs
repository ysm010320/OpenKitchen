using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Simulation
{
    /// <summary>
    /// 시뮬레이터 씬에서 시야에 고정되어 따라다니는 UI(운영 현황판, 매출 현황판, 그만하기 버튼, 주방장 자막)를
    /// 한 번에 끄고 켤 수 있게 합니다.
    ///
    /// 켜고 끄는 방법
    /// - 시야 오른쪽 아래의 작은 "UI 끄기 / UI 켜기" 버튼 (컨트롤러 레이, 맨손 가리키기·핀치, 마우스 모두 가능)
    /// - 왼손 컨트롤러 X 버튼
    /// - 키보드 H
    ///
    /// UI를 끄면 화면 표시와 입력만 멈추고 데이터 갱신은 그대로 계속됩니다. 끈 상태에서는 토글 버튼만
    /// 반투명하게 남아 다시 켤 수 있습니다. (오른손 A 버튼의 "그만하기"는 UI를 꺼도 동작합니다.)
    ///
    /// 주방장 자막은 대화를 진행하는 데 필요해서 기본적으로 끄지 않습니다. includeSubtitles 를 켜면 함께 끕니다.
    /// </summary>
    public class HeadLockedUiToggle : MonoBehaviour
    {
        [Tooltip("현재 시야 고정 UI 표시 여부입니다. 시작 상태로도 쓰입니다.")]
        public bool hudVisible = true;

        [Tooltip("켜면 주방장 자막도 함께 끕니다. 대화를 진행하려면 자막이 필요하므로 기본은 꺼짐입니다.")]
        public bool includeSubtitles = false;

        [Tooltip("끄고 켤 시야 고정 캔버스의 이름입니다.")]
        public string[] targetCanvasNames = { "SimulationDashboard", "RevenueDashboard", "EarlyStopButton" };

        public string subtitleCanvasName = "SubtitleCanvas";

        [Header("켜고 끄는 방법")]
        public bool useToggleButton = true;
        [Tooltip("시야 기준 위치(카메라 로컬, m)입니다. 그만하기 버튼 바로 아래입니다.")]
        public Vector3 buttonLocalPosition = new Vector3(0.44f, -0.46f, 1.25f);
        public bool useLeftXButton = true;
        public bool useKeyboardH = true;
        [Tooltip("마지막 상태를 기억해 다음 실행에도 유지합니다.")]
        public bool rememberState = true;

        private const string PrefKey = "HeadLockedHudVisible";

        private readonly List<Canvas> targets = new List<Canvas>();
        private float nextRefresh;
        private bool leftXWasPressed;
        private GameObject buttonObject;
        private Text buttonText;
        private Image buttonImage;
        private bool stateLoaded;

        private void Update()
        {
            if (!stateLoaded)
            {
                stateLoaded = true;
                if (rememberState) hudVisible = PlayerPrefs.GetInt(PrefKey, hudVisible ? 1 : 0) == 1;
            }

            if (Time.time >= nextRefresh)
            {
                nextRefresh = Time.time + 0.5f;
                Refresh();
            }

            HandleInput();
        }

        private void HandleInput()
        {
            if (useLeftXButton)
            {
                UnityEngine.XR.InputDevice left =
                    UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand);
                bool pressed = false;
                if (left.isValid &&
                    left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool value))
                {
                    pressed = value;
                }
                if (pressed && !leftXWasPressed) Toggle();
                leftXWasPressed = pressed;
            }

#if ENABLE_INPUT_SYSTEM
            if (useKeyboardH && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) Toggle();
#else
            if (useKeyboardH && Input.GetKeyDown(KeyCode.H)) Toggle();
#endif
        }

        public void Toggle()
        {
            SetVisible(!hudVisible);
        }

        public void SetVisible(bool visible)
        {
            hudVisible = visible;
            if (rememberState)
            {
                PlayerPrefs.SetInt(PrefKey, visible ? 1 : 0);
            }

            Apply();
            UpdateButtonVisual();
        }

        private void Refresh()
        {
            targets.Clear();
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (canvas == null) continue;

                string canvasName = canvas.gameObject.name;
                if (IsTargetName(canvasName)) targets.Add(canvas);
            }

            // 나중에 생기는 캔버스(현황판 등)에도 현재 상태를 적용합니다.
            Apply();

            if (useToggleButton)
            {
                EnsureButton();
            }
        }

        private bool IsTargetName(string canvasName)
        {
            foreach (string target in targetCanvasNames)
            {
                if (canvasName == target) return true;
            }

            return includeSubtitles && canvasName == subtitleCanvasName;
        }

        private void Apply()
        {
            foreach (Canvas canvas in targets)
            {
                if (canvas == null) continue;

                // 오브젝트를 비활성화하지 않고 그리기와 입력만 멈춰, 데이터 갱신 코드는 계속 동작하게 합니다.
                canvas.enabled = hudVisible;
                foreach (UnityEngine.EventSystems.BaseRaycaster raycaster in
                         canvas.GetComponents<UnityEngine.EventSystems.BaseRaycaster>())
                {
                    raycaster.enabled = hudVisible;
                }
            }
        }

        // ───────────── 토글 버튼 ─────────────

        private void EnsureButton()
        {
            Camera camera = Camera.main;
            if (camera == null) return;

            if (buttonObject != null)
            {
                if (buttonObject.transform.parent != camera.transform)
                {
                    buttonObject.transform.SetParent(camera.transform, false);
                }
                return;
            }

            buttonObject = new GameObject("HudToggleButton");
            Canvas canvas = buttonObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 601;
            buttonObject.AddComponent<GraphicRaycaster>();
            buttonObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(160f, 60f);

            buttonImage = buttonObject.AddComponent<Image>();
            // 다른 HUD 패널과 같은 위저드 스타일(흰 카드 + 얇은 테두리)로 맞춥니다.
            WizardSkin.MakeRounded(buttonImage, 14);
            WizardSkin.SoftShadow(buttonObject, 0.16f, 4f);
            WizardSkin.AddBorder(buttonImage.rectTransform, WizardSkin.Line, 14, 2);

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            WizardSkin.TintTransition(button);
            button.onClick.AddListener(Toggle);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(buttonObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            buttonText = textObject.AddComponent<Text>();
            buttonText.font = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Noto Sans KR", "Arial Unicode MS" }, 50);
            buttonText.fontSize = 28;
            buttonText.fontStyle = FontStyle.Bold;
            buttonText.alignment = TextAnchor.MiddleCenter;
            buttonText.color = WizardSkin.Blue;
            buttonText.raycastTarget = false;

            rect.SetParent(camera.transform, false);
            // 다른 오른쪽 패널과 같은 만큼 바깥으로 옮겨 시야 가운데를 비웁니다.
            rect.localPosition = buttonLocalPosition + new Vector3(SimulationRunner.HudEdgeShift, 0f, 0f);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one * 0.00135f;

            UpdateButtonVisual();

            // Meta Interaction SDK 레이·커서로 누릅니다(기존 손 레이는 이 버튼을 건너뜁니다).
            // 바로 위 "그만하기" 버튼과 2.6cm(캔버스 단위 약 19)밖에 떨어져 있지 않아, 기본 여백(40)을 쓰면
            // 서로의 레이 면이 겹쳐 이 버튼 위쪽이 "그만하기" 쪽으로 잡힙니다. 두 버튼 모두 여백을 8로 줄입니다.
            IsdkCanvasInput.Attach(canvas, SimulationRunner.StackedHudButtonMargin);
        }

        private void UpdateButtonVisual()
        {
            if (buttonText != null) buttonText.text = hudVisible ? "UI 끄기" : "UI 켜기";

            if (buttonImage != null)
            {
                // 꺼진 상태에서는 시야를 가리지 않도록 반투명하게 남깁니다.
                buttonImage.color = hudVisible
                    ? new Color(244f / 255f, 245f / 255f, 247f / 255f, 0.97f)
                    : new Color(244f / 255f, 245f / 255f, 247f / 255f, 0.45f);
            }
        }
    }
}
