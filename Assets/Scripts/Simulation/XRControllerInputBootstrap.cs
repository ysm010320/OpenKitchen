using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

namespace Simulation
{
    /// <summary>
    /// 씬 인스펙터에서 비어 있는 ActionBasedController의 선택/UI 클릭 입력을
    /// Quest 검지 트리거에 런타임으로 연결합니다.
    /// </summary>
    public sealed class XRControllerInputBootstrap : MonoBehaviour
    {
        private static XRControllerInputBootstrap instance;
        private readonly List<InputAction> runtimeActions = new List<InputAction>();
        private readonly List<TriggerRayBinding> triggerRays =
            new List<TriggerRayBinding>();
        private InputAction leftDialogueTrigger;
        private InputAction leftGrip;
        private InputAction rightGrip;

        private sealed class TriggerRayBinding
        {
            public Transform rayOrigin;
            public InputAction trigger;
        }

        public static bool TryGetTriggerRayThisFrame(out Ray ray)
        {
            // 맨손 핀치 클릭의 레이도 컨트롤러 트리거 레이처럼 취급합니다.
            if (HandPokeInteractor.TryGetPinchRayThisFrame(out ray))
            {
                return true;
            }

            ray = default;
            if (instance == null)
            {
                return false;
            }

            foreach (TriggerRayBinding binding in instance.triggerRays)
            {
                if (binding.rayOrigin != null && binding.trigger != null &&
                    binding.trigger.WasPressedThisFrame())
                {
                    ray = new Ray(
                        binding.rayOrigin.position,
                        binding.rayOrigin.forward);
                    return true;
                }
            }

            // ActionBasedController 검색이 실패해도 왼손 검지 트리거와
            // 씬의 Left Controller Transform으로 레이를 만들 수 있게 합니다.
            if (instance.leftDialogueTrigger != null &&
                instance.leftDialogueTrigger.WasPressedThisFrame())
            {
                GameObject leftController = GameObject.Find("Left Controller");
                Transform origin = leftController != null
                    ? leftController.transform
                    : Camera.main != null ? Camera.main.transform : null;
                if (origin != null)
                {
                    ray = new Ray(origin.position, origin.forward);
                    return true;
                }
            }

            return false;
        }

        public static bool WasLeftTriggerPressedThisFrame()
        {
            return instance != null && instance.leftDialogueTrigger != null &&
                   instance.leftDialogueTrigger.WasPressedThisFrame();
        }

        /// <summary>쟁반 서빙용: 해당 손의 그립 버튼이 눌려 있는지 반환합니다.</summary>
        public static bool IsGripPressed(bool left)
        {
            // 맨손 추적 중이면 주먹을 쥐었을 때를 그립으로 봅니다.
            if (HandTrackingBridge.IsGripPressed(left)) return true;

            if (instance == null) return false;
            InputAction grip = left ? instance.leftGrip : instance.rightGrip;
            return grip != null && grip.IsPressed();
        }

        /// <summary>쟁반 서빙용: 해당 손 컨트롤러를 진동시킵니다. 장치가 없으면 무시합니다.</summary>
        public static void SendHaptic(bool left, float amplitude, float duration)
        {
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(
                left ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);
            if (device.isValid)
            {
                device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null)
            {
                instance.StartCoroutine(instance.ConfigureNextFrame());
                return;
            }

            GameObject root = new GameObject("XR Controller Input Bootstrap");
            instance = root.AddComponent<XRControllerInputBootstrap>();
            DontDestroyOnLoad(root);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartCoroutine(ConfigureNextFrame());
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            foreach (InputAction action in runtimeActions)
            {
                action?.Disable();
                action?.Dispose();
            }
            runtimeActions.Clear();
            triggerRays.Clear();
        }

        private void Update()
        {
            foreach (TriggerRayBinding binding in triggerRays)
            {
                if (binding.rayOrigin == null || binding.trigger == null ||
                    !binding.trigger.WasPressedThisFrame())
                {
                    continue;
                }

                RaycastHit[] hits = Physics.RaycastAll(
                    binding.rayOrigin.position,
                    binding.rayOrigin.forward,
                    10f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Collide);
                System.Array.Sort(hits,
                    (left, right) => left.distance.CompareTo(right.distance));

                foreach (RaycastHit hit in hits)
                {
                    RuntimeComplaintTouch complaintTouch =
                        hit.collider.GetComponentInParent<RuntimeComplaintTouch>();
                    if (complaintTouch != null)
                    {
                        complaintTouch.ActivateFromControllerRay();
                        break;
                    }

                    TouchOrderTrigger order =
                        hit.collider.GetComponentInParent<TouchOrderTrigger>();
                    if (order == null)
                    {
                        continue;
                    }

                    order.ActivateFromControllerRay();
                    break;
                }
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StartCoroutine(ConfigureNextFrame());
        }

        private IEnumerator ConfigureNextFrame()
        {
            yield return null;
            yield return null;

            if (leftDialogueTrigger == null)
            {
                leftDialogueTrigger = CreateAction(
                    "Left Dialogue Trigger",
                    "<XRController>{LeftHand}/triggerPressed",
                    InputActionType.Button,
                    "Button");
            }

            if (leftGrip == null)
            {
                leftGrip = CreateAction(
                    "Left Grip",
                    "<XRController>{LeftHand}/gripPressed",
                    InputActionType.Button,
                    "Button");
            }

            if (rightGrip == null)
            {
                rightGrip = CreateAction(
                    "Right Grip",
                    "<XRController>{RightHand}/gripPressed",
                    InputActionType.Button,
                    "Button");
            }

            foreach (ActionBasedController controller in
                     FindObjectsByType<ActionBasedController>(
                         FindObjectsInactive.Exclude,
                         FindObjectsSortMode.None))
            {
                bool isLeft = controller.gameObject.name
                    .IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0;
                string hand = isLeft ? "LeftHand" : "RightHand";
                string prefix = isLeft ? "Left Trigger" : "Right Trigger";

                XRInteractorLineVisual lineVisual =
                    controller.GetComponent<XRInteractorLineVisual>();
                if (lineVisual != null)
                {
                    lineVisual.enabled = true;
                }

                LineRenderer lineRenderer =
                    controller.GetComponent<LineRenderer>();
                if (lineRenderer != null)
                {
                    lineRenderer.enabled = true;
                }

                InputAction select = CreateAction(
                    prefix + " Select",
                    $"<XRController>{{{hand}}}/triggerPressed",
                    InputActionType.Button,
                    "Button");
                InputAction selectValue = CreateAction(
                    prefix + " Select Value",
                    $"<XRController>{{{hand}}}/trigger",
                    InputActionType.Value,
                    "Axis");
                InputAction uiPress = CreateAction(
                    prefix + " UI Press",
                    $"<XRController>{{{hand}}}/triggerPressed",
                    InputActionType.Button,
                    "Button");
                InputAction uiPressValue = CreateAction(
                    prefix + " UI Press Value",
                    $"<XRController>{{{hand}}}/trigger",
                    InputActionType.Value,
                    "Axis");

                controller.selectAction = new InputActionProperty(select);
                controller.selectActionValue = new InputActionProperty(selectValue);
                controller.uiPressAction = new InputActionProperty(uiPress);
                controller.uiPressActionValue = new InputActionProperty(uiPressValue);

                triggerRays.Add(new TriggerRayBinding
                {
                    rayOrigin = controller.transform,
                    trigger = uiPress
                });
            }
        }

        private InputAction CreateAction(
            string name,
            string binding,
            InputActionType type,
            string expectedControlType)
        {
            InputAction action = new InputAction(
                name,
                type,
                binding,
                expectedControlType: expectedControlType);
            action.Enable();
            runtimeActions.Add(action);
            return action;
        }
    }
}
