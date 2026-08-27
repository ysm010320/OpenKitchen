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

        private sealed class TriggerRayBinding
        {
            public Transform rayOrigin;
            public InputAction trigger;
        }

        public static bool TryGetTriggerRayThisFrame(out Ray ray)
        {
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
