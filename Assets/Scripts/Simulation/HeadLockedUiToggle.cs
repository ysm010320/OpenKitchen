using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Simulation
{
    /// <summary>
    /// 시뮬레이터 씬의 상태 창(운영 현황, 매출, 키오스크 주문 — 2026-11-19 부터 몸을 따라가는 StatusWindows)을
    /// 한 번에 끄고 켤 수 있게 합니다. 주방 주문 내역판은 패스스루(주방) 쪽이라 여기서 다루지 않습니다.
    ///
    /// 켜고 끄는 방법
    /// - 왼손 손바닥을 얼굴 쪽으로 향하고 엄지·검지 핀치, 컨트롤러 메뉴 버튼 (WristMenu 가 Toggle 을 부름)
    /// - 왼손 컨트롤러 X 버튼
    /// - 키보드 H
    /// (2026-11-18 시야 오른쪽 아래의 "UI 끄기 / UI 켜기" 버튼은 없앴습니다. 상태 창은 읽기 전용입니다.)
    ///
    /// UI를 끄면 화면 표시와 입력만 멈추고 데이터 갱신은 그대로 계속됩니다.
    /// 주방장 자막은 대화를 진행하는 데 필요해서 기본적으로 끄지 않습니다. includeSubtitles 를 켜면 함께 끕니다.
    /// 대상 캔버스 이름과 X 버튼 사용 여부는 씬(VRSimulationScene)에 저장된 값이 쓰입니다.
    /// </summary>
    public class HeadLockedUiToggle : MonoBehaviour
    {
        [Tooltip("현재 시야 고정 UI 표시 여부입니다. 시작 상태로도 쓰입니다.")]
        public bool hudVisible = true;

        [Tooltip("켜면 주방장 자막도 함께 끕니다. 대화를 진행하려면 자막이 필요하므로 기본은 꺼짐입니다.")]
        public bool includeSubtitles = false;

        [Tooltip("끄고 켤 시야 고정 캔버스의 이름입니다.")]
        public string[] targetCanvasNames = { "SimulationDashboard", "RevenueDashboard", "KioskOrderBoard" };

        public string subtitleCanvasName = "SubtitleCanvas";

        [Header("켜고 끄는 방법")]
        public bool useLeftXButton = true;
        public bool useKeyboardH = true;
        [Tooltip("마지막 상태를 기억해 다음 실행에도 유지합니다.")]
        public bool rememberState = true;

        private const string PrefKey = "HeadLockedHudVisible";

        private readonly List<Canvas> targets = new List<Canvas>();
        private float nextRefresh;
        private bool leftXWasPressed;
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
    }
}
