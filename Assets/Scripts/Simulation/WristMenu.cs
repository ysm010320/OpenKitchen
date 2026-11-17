using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Simulation
{
    /// <summary>
    /// 시뮬레이션의 손목 설정 창, 상태 창 켜고 끄기, 그만하기 확인 창을 맡습니다(2026-11-18).
    ///
    /// 여는 방법
    /// - 설정 창: 왼손 손바닥을 얼굴 쪽으로 향하고 엄지·중지 핀치 / 왼손 컨트롤러 Y
    /// - 상태 창(운영 현황·매출 현황·키오스크 주문판) 켜고 끄기: 왼손 손바닥을 얼굴 쪽으로 향하고 엄지·검지 핀치
    ///   (Meta 왼손 메뉴 제스처라 앱에 메뉴 버튼으로 들어옴, 컨트롤러 메뉴 버튼도 같음). 왼손 X·키보드 H 는 HeadLockedUiToggle 이 받음
    /// - 그만하기 확인 창: 설정 창의 종료 버튼 / 오른손 B(SimulationRunner) / 키보드 Esc
    ///
    /// 헤드셋에서 확인한 것(2026-11-18): 손바닥을 향하면 OVRHand.IsSystemGestureInProgress 가 켜지고, 이때
    /// 엄지·검지 핀치는 메뉴 버튼(Start)으로, 엄지·중지 핀치는 중지 핀치로만 들어와 서로 섞이지 않음.
    /// 손바닥을 돌리면 중지 핀치는 그대로 들어오므로 설정 창은 손바닥을 향한 동안에만 엽니다.
    ///
    /// 창은 열리는 순간 손목 위(설정) 또는 눈앞(확인)에 놓이고 그 뒤로는 그 자리에 머뭅니다.
    /// 손을 계속 따라오면 오른손으로 누를 때 창이 같이 움직이기 때문입니다. 플레이어가 이동하면 같이 옮겨집니다.
    /// </summary>
    public sealed class WristMenu : MonoBehaviour
    {
        // 손목 기준 창 위치(m): 위로, 그리고 얼굴 쪽으로 조금
        private const float SettingsAboveWrist = 0.16f;
        private const float SettingsTowardHead = 0.06f;
        private const float ConfirmDistance = 0.6f;
        private const float PcDistance = 0.8f;
        // 같은 제스처가 한 번 핀치에 여러 번 잡히지 않게 막는 시간(초)
        private const float GestureCooldown = 0.4f;

        private SimulationRunner runner;
        private HudWindow settingsWindow;
        private HudWindow confirmWindow;
        private Image lightSegment;
        private Image darkSegment;
        private TextMeshProUGUI lightLabel;
        private TextMeshProUGUI darkLabel;
        // 설정 창 아래 버튼 안내: 컨트롤러면 X·Y·B 아이콘, 맨손이면 제스처 안내 글
        private readonly System.Collections.Generic.List<GameObject> controllerHints =
            new System.Collections.Generic.List<GameObject>();
        private GameObject handHint;
        private bool hintShowsHands;

        private OVRHand leftHand;
        private float nextHandSearch;
        private bool middleWasPinching;
        private bool leftYWasPressed;
        private float nextGestureTime;

        public void Init(SimulationRunner owner)
        {
            runner = owner;
        }

        private void OnEnable()
        {
            HudTheme.Changed += RefreshThemeSegments;
        }

        private void OnDisable()
        {
            HudTheme.Changed -= RefreshThemeSegments;
        }

        private void Update()
        {
            if (XRSettings.isDeviceActive)
            {
                HandleHandGestures();
                HandleLeftY();
            }

            if (settingsWindow != null && settingsWindow.gameObject.activeSelf) RefreshHintRow(false);

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ToggleStopConfirm();
#else
            if (Input.GetKeyDown(KeyCode.Escape)) ToggleStopConfirm();
#endif
        }

        // ───────────── 입력 ─────────────

        private void HandleHandGestures()
        {
            // 왼손 메뉴 제스처(엄지·검지) 또는 컨트롤러 메뉴 버튼 → 상태 창
            if (OVRInput.GetDown(OVRInput.Button.Start) && Time.time >= nextGestureTime)
            {
                nextGestureTime = Time.time + GestureCooldown;
                ToggleStatus();
            }

            OVRHand hand = FindLeftHand();
            bool pinching = hand != null && hand.IsTracked && hand.GetFingerIsPinching(OVRHand.HandFinger.Middle);
            bool palmFacing = hand != null && hand.IsSystemGestureInProgress;
            if (pinching && !middleWasPinching && palmFacing && Time.time >= nextGestureTime)
            {
                nextGestureTime = Time.time + GestureCooldown;
                ToggleSettings();
            }
            middleWasPinching = pinching;
        }

        private void HandleLeftY()
        {
            UnityEngine.XR.InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            bool pressed = left.isValid &&
                           left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool value) && value;
            if (pressed && !leftYWasPressed) ToggleSettings();
            leftYWasPressed = pressed;
        }

        private OVRHand FindLeftHand()
        {
            if (leftHand != null && leftHand.isActiveAndEnabled) return leftHand;
            if (Time.time < nextHandSearch) return null;
            nextHandSearch = Time.time + 1f;

            foreach (OVRHand hand in FindObjectsByType<OVRHand>(FindObjectsSortMode.None))
            {
                string type = ((OVRSkeleton.IOVRSkeletonDataProvider)hand).GetSkeletonType().ToString();
                if (!type.Contains("Left")) continue;
                leftHand = hand;
                return hand;
            }

            return null;
        }

        // ───────────── 동작 ─────────────

        private static void ToggleStatus()
        {
            HeadLockedUiToggle toggle = FindFirstObjectByType<HeadLockedUiToggle>();
            if (toggle != null) toggle.Toggle();
        }

        public void ToggleSettings()
        {
            if (settingsWindow != null && settingsWindow.gameObject.activeSelf)
            {
                settingsWindow.Show(false);
                return;
            }

            EnsureSettingsWindow();
            RefreshHintRow(true);
            PlaceSettingsWindow();
            settingsWindow.Show(true);
        }

        public void ToggleStopConfirm()
        {
            if (confirmWindow != null && confirmWindow.gameObject.activeSelf)
            {
                confirmWindow.Show(false);
                return;
            }

            ShowStopConfirm();
        }

        public void ShowStopConfirm()
        {
            EnsureConfirmWindow();
            PlaceInFront(confirmWindow.transform, XRSettings.isDeviceActive ? ConfirmDistance : PcDistance);
            confirmWindow.Show(true);
        }

        // ───────────── 창 만들기 ─────────────

        private void EnsureSettingsWindow()
        {
            if (settingsWindow != null) return;

            const float width = 360f;
            const float height = 280f;
            settingsWindow = HudWindow.Create("WristSettingsWindow", new Vector2(width, height));
            RectTransform panel = settingsWindow.Content;

            settingsWindow.AddText(panel, new Rect(24f, 18f, 220f, 40f), "설정", 26f, HudTheme.Role.Title,
                TextAlignmentOptions.MidlineLeft, true);
            settingsWindow.AddButton(panel, new Rect(width - 64f, 16f, 44f, 44f), "×", 26f,
                HudTheme.Role.Row, HudTheme.Role.Text, 22, () => settingsWindow.Show(false));

            // 화면 모드: 밝게 / 어둡게
            settingsWindow.AddImage(panel, new Rect(24f, 72f, width - 48f, 1f), HudTheme.Role.Line, 0);
            settingsWindow.AddText(panel, new Rect(24f, 88f, 140f, 44f), "화면 모드", 20f, HudTheme.Role.Text,
                TextAlignmentOptions.MidlineLeft);
            Button lightButton = settingsWindow.AddButton(panel, new Rect(width - 200f, 88f, 84f, 44f), "밝게", 18f,
                HudTheme.Role.Row, HudTheme.Role.Text, 12, () => HudTheme.IsDark = false);
            Button darkButton = settingsWindow.AddButton(panel, new Rect(width - 108f, 88f, 84f, 44f), "어둡게", 18f,
                HudTheme.Role.Row, HudTheme.Role.Text, 12, () => HudTheme.IsDark = true);
            lightSegment = (Image)lightButton.targetGraphic;
            darkSegment = (Image)darkButton.targetGraphic;
            lightLabel = lightButton.GetComponentInChildren<TextMeshProUGUI>();
            darkLabel = darkButton.GetComponentInChildren<TextMeshProUGUI>();
            RefreshThemeSegments();

            settingsWindow.AddImage(panel, new Rect(24f, 146f, width - 48f, 1f), HudTheme.Role.Line, 0);
            settingsWindow.AddButton(panel, new Rect(24f, 162f, width - 48f, 48f), "시뮬레이션 종료", 20f,
                HudTheme.Role.DangerFill, HudTheme.Role.OnDanger, 24, ShowStopConfirm);

            // 버튼 안내
            settingsWindow.AddImage(panel, new Rect(24f, 224f, width - 48f, 1f), HudTheme.Role.Line, 0);
            AddControllerHint(panel, 24f, ControllerIcons.Button.X, "상태 창");
            AddControllerHint(panel, 136f, ControllerIcons.Button.Y, "설정");
            AddControllerHint(panel, 248f, ControllerIcons.Button.B, "종료");
            handHint = settingsWindow.AddText(panel, new Rect(24f, 234f, width - 48f, 36f),
                "왼손 손바닥을 보이고  엄지·검지 <b>상태 창</b>  ·  엄지·중지 <b>설정</b>", 14f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center).gameObject;
            RefreshHintRow(true);

            settingsWindow.AttachInput();
            settingsWindow.Show(false);
        }

        private void AddControllerHint(RectTransform panel, float x, ControllerIcons.Button button, string text)
        {
            controllerHints.Add(settingsWindow.AddIcon(panel, new Rect(x, 236f, 30f, 34f), button,
                HudTheme.Role.TextSub).gameObject);
            controllerHints.Add(settingsWindow.AddText(panel, new Rect(x + 36f, 236f, 70f, 34f), text, 16f,
                HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft).gameObject);
        }

        /// <summary>지금 맨손이면 제스처 안내, 컨트롤러(또는 PC)면 버튼 아이콘 안내를 보여 줍니다.</summary>
        private void RefreshHintRow(bool force)
        {
            if (handHint == null) return;

            OVRInput.Controller active = XRSettings.isDeviceActive ? OVRInput.GetActiveController() : OVRInput.Controller.None;
            bool hands = (active & OVRInput.Controller.Hands) != 0 && (active & OVRInput.Controller.Touch) == 0;
            if (!force && hands == hintShowsHands) return;

            hintShowsHands = hands;
            handHint.SetActive(hands);
            foreach (GameObject hint in controllerHints) hint.SetActive(!hands);
        }

        private void EnsureConfirmWindow()
        {
            if (confirmWindow != null) return;

            const float width = 420f;
            const float height = 190f;
            confirmWindow = HudWindow.Create("StopConfirmWindow", new Vector2(width, height));
            RectTransform panel = confirmWindow.Content;

            confirmWindow.AddText(panel, new Rect(28f, 22f, width - 56f, 40f), "시뮬레이션을 끝낼까요?", 24f,
                HudTheme.Role.Title, TextAlignmentOptions.MidlineLeft, true);
            confirmWindow.AddText(panel, new Rect(28f, 62f, width - 56f, 50f), "지금까지 기록으로 결과 보고서를 만듭니다.", 18f,
                HudTheme.Role.TextSub, TextAlignmentOptions.TopLeft);
            confirmWindow.AddButton(panel, new Rect(width - 268f, 124f, 112f, 46f), "취소", 20f,
                HudTheme.Role.Row, HudTheme.Role.Text, 23, () => confirmWindow.Show(false));
            confirmWindow.AddButton(panel, new Rect(width - 144f, 124f, 116f, 46f), "끝내기", 20f,
                HudTheme.Role.DangerFill, HudTheme.Role.OnDanger, 23, FinishSimulation);

            confirmWindow.AttachInput();
            confirmWindow.Show(false);
        }

        private void FinishSimulation()
        {
            if (confirmWindow != null) confirmWindow.Show(false);
            if (settingsWindow != null) settingsWindow.Show(false);
            if (runner != null) runner.RequestEarlyStop();
        }

        private void RefreshThemeSegments()
        {
            if (settingsWindow == null) return;
            bool dark = HudTheme.IsDark;
            settingsWindow.SetRole(lightSegment, dark ? HudTheme.Role.Row : HudTheme.Role.AccentFill);
            settingsWindow.SetRole(lightLabel, dark ? HudTheme.Role.Text : HudTheme.Role.OnAccent);
            settingsWindow.SetRole(darkSegment, dark ? HudTheme.Role.AccentFill : HudTheme.Role.Row);
            settingsWindow.SetRole(darkLabel, dark ? HudTheme.Role.OnAccent : HudTheme.Role.Text);
        }

        // ───────────── 위치 ─────────────

        private void PlaceSettingsWindow()
        {
            Camera head = Camera.main;
            OVRCameraRig rig = FindFirstObjectByType<OVRCameraRig>();
            if (!XRSettings.isDeviceActive || head == null || rig == null || rig.leftHandAnchor == null)
            {
                PlaceInFront(settingsWindow.transform, PcDistance);
                return;
            }

            Vector3 wrist = rig.leftHandAnchor.position;
            Vector3 towardHead = head.transform.position - wrist;
            towardHead.y = 0f;
            Vector3 position = wrist + Vector3.up * SettingsAboveWrist +
                               (towardHead.sqrMagnitude > 0.0001f ? towardHead.normalized * SettingsTowardHead : Vector3.zero);
            Place(settingsWindow.transform, position, head.transform.position);
        }

        private static void PlaceInFront(Transform window, float distance)
        {
            Camera head = Camera.main;
            if (head == null) return;

            Vector3 forward = head.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            Vector3 position = head.transform.position + forward.normalized * distance + Vector3.down * 0.1f;
            Place(window, position, head.transform.position);
        }

        /// <summary>창을 놓고 얼굴 쪽을 보게 합니다. 플레이어가 이동하면 같이 옮겨지도록 리그 루트 아래에 둡니다.</summary>
        private static void Place(Transform window, Vector3 position, Vector3 headPosition)
        {
            Camera head = Camera.main;
            Transform rigRoot = head != null ? head.transform.root : null;
            if (rigRoot != null && window.parent != rigRoot) window.SetParent(rigRoot, true);

            window.position = position;
            Vector3 away = position - headPosition;
            if (away.sqrMagnitude > 0.0001f) window.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}
