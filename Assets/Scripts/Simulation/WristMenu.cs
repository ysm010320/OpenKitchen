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
    /// 설정 창은 몸을 따라갑니다(2026-11-19): 열리면 몸 앞 조금 아래에 놓이고, 몸을 크게 돌리거나(30도 넘게)
    /// 자리를 옮기면(25cm 넘게) 천천히 다시 앞으로 옵니다. 고개를 살짝 돌리거나 누르려고 몸을 기울이는 정도로는
    /// 움직이지 않아 누르기 편합니다. 스틱 이동·텔레포트·스냅 회전은 리그와 함께 바로 따라옵니다.
    /// 확인 창은 열리는 순간 눈앞에 놓이고 그 자리에 머뭅니다.
    /// </summary>
    public sealed class WristMenu : MonoBehaviour
    {
        // 설정 창 몸 따라가기: 몸 앞 거리(m), 눈보다 아래로 내릴 높이(m)
        private const float SettingsDistance = 0.5f;
        private const float SettingsDrop = 0.22f;
        private const float ConfirmDistance = 0.6f;
        // 설정 창이 열려 있을 때 확인 창을 설정 창보다 얼굴 쪽으로 이만큼 앞에 둡니다(m)
        private const float ConfirmAheadOfSettings = 0.06f;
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
        // 창 배치: 직접 놓기 / 따라오기 (2026-11-23, HudPlacement)
        private TextMeshProUGUI placementTitle;
        private Button placeButton;
        private Button followButton;
        private Image placeSegment;
        private Image followSegment;
        private TextMeshProUGUI placeLabel;
        private TextMeshProUGUI followLabel;

        // 두 버튼 중 하나를 고르는 줄의 버튼 배경과 글자
        private sealed class Segment
        {
            public Image Left;
            public Image Right;
            public TextMeshProUGUI LeftLabel;
            public TextMeshProUGUI RightLabel;
        }

        // 회전: 끊어서 / 부드럽게, 이동 방식: 스틱 / 텔레포트 (2026-11-28, 시뮬레이션에만 있음)
        private Segment turnSegments;
        private Segment moveSegments;
        // 결과 씬에서 쓸 때: 종료 버튼이 메인메뉴로 가기, 확인 창 문구도 메인메뉴로 가는 내용
        private bool resultMode;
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

        // 몸 따라가기 기준(30도·25cm 넘게 움직이면 천천히 따라옴, HudBodyFollow 공용)
        private readonly HudBodyFollow bodyFollow = new HudBodyFollow();

        public void Init(SimulationRunner owner)
        {
            runner = owner;
        }

        /// <summary>
        /// 결과 씬용으로 씁니다(2026-11-23). 설정 창은 같고(Y·왼손 엄지·중지로 열기, 화면 모드, 창 배치),
        /// 종료 버튼과 확인 창이 메인메뉴로 가기가 됩니다. 결과 씬에는 상태 창이 없어 상태 창 안내는 뺍니다.
        /// </summary>
        public void InitForResultScene()
        {
            resultMode = true;
        }

        private void OnEnable()
        {
            HudTheme.Changed += RefreshThemeSegments;
            HudPlacement.Changed += RefreshPlacementSegments;
            HudPlacement.KitchenChanged += OnKitchenChanged;
            VrLocomotionPrefs.Changed += RefreshLocomotionSegments;
            RefreshPlacementSegments();
        }

        private void OnDisable()
        {
            HudTheme.Changed -= RefreshThemeSegments;
            HudPlacement.Changed -= RefreshPlacementSegments;
            HudPlacement.KitchenChanged -= OnKitchenChanged;
            VrLocomotionPrefs.Changed -= RefreshLocomotionSegments;
        }

        private void Update()
        {
            if (XRSettings.isDeviceActive)
            {
                HandleHandGestures();
                HandleLeftY();
            }

            if (settingsWindow != null && settingsWindow.gameObject.activeSelf)
            {
                RefreshHintRow(false);
                FollowBody(false);
                KeepConfirmInFront();
            }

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
            settingsWindow.Show(true);
            FollowBody(true);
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
            KeepConfirmInFront();
            confirmWindow.Show(true);
        }

        // ───────────── 창 만들기 ─────────────

        private void EnsureSettingsWindow()
        {
            if (settingsWindow != null) return;

            const float width = 360f;
            // 시뮬레이션에만 있는 줄(회전, 이동 방식, 눈높이) 하나의 높이
            const float simRowHeight = 72f;
            // '컨트롤러' 섹션 제목 줄 높이
            const float sectionTitleHeight = 36f;
            // 창 배치 아래 '창 배치 초기화' 버튼 줄 높이(결과 씬·시뮬레이션 모두)
            const float resetRowHeight = 54f;
            float height = (resultMode ? 352f : 352f + simRowHeight * 3f + sectionTitleHeight) + resetRowHeight;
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

            // 창 배치: 직접 놓기 / 따라오기 (2026-11-23). 결과 보고서 창과 시뮬레이션 상태 창이 따릅니다(2026-11-28).
            settingsWindow.AddImage(panel, new Rect(24f, 146f, width - 48f, 1f), HudTheme.Role.Line, 0);
            placementTitle = settingsWindow.AddText(panel, new Rect(24f, 160f, 110f, 44f), "창 배치", 20f, HudTheme.Role.Text,
                TextAlignmentOptions.MidlineLeft);
            placeButton = settingsWindow.AddButton(panel, new Rect(width - 224f, 160f, 100f, 44f), "직접 놓기", 17f,
                HudTheme.Role.Row, HudTheme.Role.Text, 12, () => HudPlacement.Follow = false);
            followButton = settingsWindow.AddButton(panel, new Rect(width - 116f, 160f, 92f, 44f), "따라오기", 17f,
                HudTheme.Role.Row, HudTheme.Role.Text, 12, () => HudPlacement.Follow = true);
            placeSegment = (Image)placeButton.targetGraphic;
            followSegment = (Image)followButton.targetGraphic;
            placeLabel = placeButton.GetComponentInChildren<TextMeshProUGUI>();
            followLabel = followButton.GetComponentInChildren<TextMeshProUGUI>();
            RefreshPlacementSegments();

            // 창 배치 초기화(2026-11-28): 옮기거나 키운 창을 모두 지금 보는 방향의 처음 기본 자리·기본 크기로 되돌립니다.
            settingsWindow.AddButton(panel, new Rect(24f, 216f, width - 48f, 40f), "창 배치 초기화", 17f,
                HudTheme.Role.Row, HudTheme.Role.Text, 12, HudPlacement.RequestReset);

            // 회전·이동 방식·눈높이는 결과 씬에 이동 리그가 없어 시뮬레이션에만 둡니다(2026-11-28).
            float y = 218f + resetRowHeight;
            if (!resultMode)
            {
                // '컨트롤러' 섹션: 회전(끊어서 / 부드럽게), 이동 방식(스틱 / 텔레포트) (VrLocomotionPrefs → IsdkLocomotionBridge).
                // 맨손 제스처에는 적용되지 않습니다. 회전은 PC Q/E 회전에도 적용됩니다.
                settingsWindow.AddImage(panel, new Rect(24f, y, width - 48f, 1f), HudTheme.Role.Line, 0);
                settingsWindow.AddText(panel, new Rect(24f, y + 12f, width - 48f, 24f), "컨트롤러", 14f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft, true);
                y += sectionTitleHeight;
                turnSegments = AddSegmentRow(panel, width, y, "회전", "끊어서", "부드럽게",
                    () => VrLocomotionPrefs.SmoothTurn = false, () => VrLocomotionPrefs.SmoothTurn = true, false);
                y += simRowHeight;
                moveSegments = AddSegmentRow(panel, width, y, "이동 방식", "스틱", "텔레포트",
                    () => VrLocomotionPrefs.TeleportMove = false, () => VrLocomotionPrefs.TeleportMove = true, false);
                y += simRowHeight;
                RefreshLocomotionSegments();

                // 눈높이: 다시 맞추기. 지금 자세 그대로 손님 눈높이에 맞춥니다(PlayerLocomotion.AlignEyeHeight).
                settingsWindow.AddImage(panel, new Rect(24f, y, width - 48f, 1f), HudTheme.Role.Line, 0);
                settingsWindow.AddText(panel, new Rect(24f, y + 12f, 160f, 30f), "눈높이", 20f, HudTheme.Role.Text,
                    TextAlignmentOptions.MidlineLeft);
                settingsWindow.AddText(panel, new Rect(24f, y + 40f, 180f, 22f), "앉아도 서도 손님 눈높이로", 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
                settingsWindow.AddButton(panel, new Rect(width - 148f, y + 14f, 124f, 44f), "다시 맞추기", 17f,
                    HudTheme.Role.Row, HudTheme.Role.Text, 12, AlignEyeHeight);
                y += simRowHeight;
            }

            settingsWindow.AddImage(panel, new Rect(24f, y, width - 48f, 1f), HudTheme.Role.Line, 0);
            settingsWindow.AddButton(panel, new Rect(24f, y + 16f, width - 48f, 48f), resultMode ? "메인메뉴로" : "시뮬레이션 종료", 20f,
                HudTheme.Role.DangerFill, HudTheme.Role.OnDanger, 24, ShowStopConfirm);

            // 버튼 안내
            settingsWindow.AddImage(panel, new Rect(24f, y + 78f, width - 48f, 1f), HudTheme.Role.Line, 0);
            float hintY = y + 90f;
            if (resultMode)
            {
                AddControllerHint(panel, 24f, hintY, ControllerIcons.Button.Y, "설정");
                AddControllerHint(panel, 136f, hintY, ControllerIcons.Button.A, "다음");
            }
            else
            {
                AddControllerHint(panel, 24f, hintY, ControllerIcons.Button.X, "상태 창");
                AddControllerHint(panel, 136f, hintY, ControllerIcons.Button.Y, "설정");
                AddControllerHint(panel, 248f, hintY, ControllerIcons.Button.B, "종료");
            }
            handHint = settingsWindow.AddText(panel, new Rect(24f, y + 88f, width - 48f, 36f),
                resultMode
                    ? "왼손 손바닥을 보이고  엄지·중지 <b>설정</b>"
                    : "왼손 손바닥을 보이고  엄지·검지 <b>상태 창</b>  ·  엄지·중지 <b>설정</b>", 14f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center).gameObject;
            RefreshHintRow(true);

            settingsWindow.AttachInput();
            settingsWindow.Show(false);
        }

        private void AddControllerHint(RectTransform panel, float x, float y, ControllerIcons.Button button, string text)
        {
            controllerHints.Add(settingsWindow.AddIcon(panel, new Rect(x, y, 30f, 34f), button,
                HudTheme.Role.TextSub).gameObject);
            controllerHints.Add(settingsWindow.AddText(panel, new Rect(x + 36f, y, 70f, 34f), text, 16f,
                HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft).gameObject);
        }

        /// <summary>
        /// 왼쪽·오른쪽 두 버튼 중 하나를 고르는 줄(왼쪽에 이름)을 만듭니다. 섹션 안의 줄은 구분선 없이(topLine false) 묶어 보입니다.
        /// </summary>
        private Segment AddSegmentRow(RectTransform panel, float width, float y, string label, string leftText,
            string rightText, UnityEngine.Events.UnityAction onLeft, UnityEngine.Events.UnityAction onRight, bool topLine)
        {
            if (topLine) settingsWindow.AddImage(panel, new Rect(24f, y, width - 48f, 1f), HudTheme.Role.Line, 0);
            settingsWindow.AddText(panel, new Rect(24f, y + 14f, 140f, 44f), label, 20f, HudTheme.Role.Text,
                TextAlignmentOptions.MidlineLeft);
            Button left = settingsWindow.AddButton(panel, new Rect(width - 200f, y + 14f, 84f, 44f), leftText, 17f,
                HudTheme.Role.Row, HudTheme.Role.Text, 12, onLeft);
            Button right = settingsWindow.AddButton(panel, new Rect(width - 108f, y + 14f, 84f, 44f), rightText, 17f,
                HudTheme.Role.Row, HudTheme.Role.Text, 12, onRight);
            return new Segment
            {
                Left = (Image)left.targetGraphic,
                Right = (Image)right.targetGraphic,
                LeftLabel = left.GetComponentInChildren<TextMeshProUGUI>(),
                RightLabel = right.GetComponentInChildren<TextMeshProUGUI>()
            };
        }

        private void RefreshLocomotionSegments()
        {
            if (settingsWindow == null) return;
            SetSegment(turnSegments, VrLocomotionPrefs.SmoothTurn);
            SetSegment(moveSegments, VrLocomotionPrefs.TeleportMove);
        }

        /// <summary>고른 쪽 버튼을 강조색으로 칠합니다(rightOn 이면 오른쪽).</summary>
        private void SetSegment(Segment segment, bool rightOn)
        {
            if (segment == null) return;
            settingsWindow.SetRole(segment.Left, rightOn ? HudTheme.Role.Row : HudTheme.Role.AccentFill);
            settingsWindow.SetRole(segment.LeftLabel, rightOn ? HudTheme.Role.Text : HudTheme.Role.OnAccent);
            settingsWindow.SetRole(segment.Right, rightOn ? HudTheme.Role.AccentFill : HudTheme.Role.Row);
            settingsWindow.SetRole(segment.RightLabel, rightOn ? HudTheme.Role.OnAccent : HudTheme.Role.Text);
        }

        private static void AlignEyeHeight()
        {
            PlayerLocomotion locomotion = FindFirstObjectByType<PlayerLocomotion>();
            if (locomotion != null) locomotion.AlignEyeHeight();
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
            // 겹쳐 보일 때 설정 창(700)보다 위에 그립니다.
            confirmWindow.GetComponent<Canvas>().sortingOrder = 710;
            RectTransform panel = confirmWindow.Content;

            confirmWindow.AddText(panel, new Rect(28f, 22f, width - 56f, 40f),
                resultMode ? "메인메뉴로 갈까요?" : "시뮬레이션을 끝낼까요?", 24f,
                HudTheme.Role.Title, TextAlignmentOptions.MidlineLeft, true);
            confirmWindow.AddText(panel, new Rect(28f, 62f, width - 56f, 50f),
                resultMode ? "결과 보고서를 닫고 메인메뉴로 돌아갑니다." : "지금까지 기록으로 결과 보고서를 만듭니다.", 18f,
                HudTheme.Role.TextSub, TextAlignmentOptions.TopLeft);
            confirmWindow.AddButton(panel, new Rect(width - 268f, 124f, 112f, 46f), "취소", 20f,
                HudTheme.Role.Row, HudTheme.Role.Text, 23, () => confirmWindow.Show(false));
            confirmWindow.AddButton(panel, new Rect(width - 144f, 124f, 116f, 46f), resultMode ? "메인메뉴로" : "끝내기", 20f,
                HudTheme.Role.DangerFill, HudTheme.Role.OnDanger, 23, FinishSimulation);

            confirmWindow.AttachInput();
            confirmWindow.Show(false);
        }

        private void FinishSimulation()
        {
            if (confirmWindow != null) confirmWindow.Show(false);
            if (settingsWindow != null) settingsWindow.Show(false);
            if (resultMode)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
                return;
            }
            if (runner != null) runner.RequestEarlyStop();
        }

        private void OnKitchenChanged(bool inKitchen)
        {
            RefreshPlacementSegments();
        }

        /// <summary>
        /// 창 배치 [직접 놓기 | 따라오기] 표시. 주방(패스스루) 안에서는 늘 직접 놓기라(2026-11-29) 두 버튼을 끄고 흐리게 둡니다.
        /// 고른 값은 그대로 저장돼 있어 주방에서 나오면 다시 켜집니다.
        /// </summary>
        private void RefreshPlacementSegments()
        {
            if (settingsWindow == null || placeSegment == null) return;
            bool locked = HudPlacement.InKitchen;
            placeButton.interactable = !locked;
            followButton.interactable = !locked;
            settingsWindow.SetRole(placementTitle, locked ? HudTheme.Role.TextSub : HudTheme.Role.Text);
            if (locked)
            {
                settingsWindow.SetRole(placeSegment, HudTheme.Role.Row);
                settingsWindow.SetRole(placeLabel, HudTheme.Role.TextSub);
                settingsWindow.SetRole(followSegment, HudTheme.Role.Row);
                settingsWindow.SetRole(followLabel, HudTheme.Role.TextSub);
                return;
            }

            bool follow = HudPlacement.Follow;
            settingsWindow.SetRole(placeSegment, follow ? HudTheme.Role.Row : HudTheme.Role.AccentFill);
            settingsWindow.SetRole(placeLabel, follow ? HudTheme.Role.Text : HudTheme.Role.OnAccent);
            settingsWindow.SetRole(followSegment, follow ? HudTheme.Role.AccentFill : HudTheme.Role.Row);
            settingsWindow.SetRole(followLabel, follow ? HudTheme.Role.OnAccent : HudTheme.Role.Text);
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

        /// <summary>
        /// 설정 창을 몸 앞에 둡니다. 계산은 리그 안 좌표로 해서, 스틱 이동·텔레포트·스냅 회전으로 리그가
        /// 움직이면 창도 바로 같이 움직이고, 실제로 몸을 돌리거나 걸었을 때만 천천히 따라옵니다.
        /// </summary>
        private void FollowBody(bool snap)
        {
            Camera head = Camera.main;
            if (head == null) return;
            Transform rigRoot = head.transform.root;
            Transform window = settingsWindow.transform;
            if (window.parent != rigRoot) window.SetParent(rigRoot, true);

            bodyFollow.Update(rigRoot, head.transform, snap);
            Vector3 anchor = bodyFollow.AnchorPosition;

            float distance = XRSettings.isDeviceActive ? SettingsDistance : PcDistance;
            Vector3 targetLocal = anchor + bodyFollow.AnchorRotation * Vector3.forward * distance +
                                  Vector3.down * SettingsDrop;
            // 창은 기준 머리 위치를 바라보게 해서 아래에 있어도 비스듬히 얼굴 쪽을 향합니다.
            Vector3 away = targetLocal - anchor;
            Quaternion rotationLocal = away.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(away.normalized, Vector3.up)
                : window.localRotation;

            window.localPosition = targetLocal;
            window.localRotation = rotationLocal;
        }

        /// <summary>
        /// 설정 창이 열려 있으면 확인 창을 설정 창 바로 앞(얼굴 쪽 6cm)에 겹쳐 둡니다.
        /// 설정 창이 몸을 따라 움직여도 확인 창이 항상 앞에 보이고 레이도 확인 창에 먼저 닿습니다.
        /// </summary>
        private void KeepConfirmInFront()
        {
            if (confirmWindow == null || !confirmWindow.gameObject.activeSelf) return;
            if (settingsWindow == null || !settingsWindow.gameObject.activeSelf) return;

            Transform settings = settingsWindow.transform;
            Transform confirm = confirmWindow.transform;
            if (confirm.parent != settings.parent) confirm.SetParent(settings.parent, true);
            // 창의 앞(forward)은 얼굴 반대쪽이라 back 이 얼굴 쪽입니다.
            confirm.localPosition = settings.localPosition + settings.localRotation * Vector3.back * ConfirmAheadOfSettings;
            confirm.localRotation = settings.localRotation;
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
