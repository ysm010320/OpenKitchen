using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;

namespace Simulation
{
    /// <summary>
    /// 주방(전체 패스스루)에서 컨트롤러 레이가 UI를 통과하지 않고 UI 면에서 딱 멈추게 하고,
    /// 버튼 위에서는 핸드트래킹 포인터처럼 하늘색으로 바뀌게 합니다.
    /// Unity XR 기본 레이 선은 이 프로젝트의 런타임 UI를 인식하지 못해 끝까지 뻗기 때문에,
    /// 주방 안에서는 기본 선을 끄고 같은 레이로 UI 면을 직접 검사하는 선을 대신 그립니다.
    /// 눌리는 곳 판정(HandleKitchenControllerTrigger)과 같은 레이를 써서 보이는 대로 눌립니다.
    /// </summary>
    public partial class SimulationRunner
    {
        private const float KitchenPointerWidth = 0.003f;
        private const float KitchenPointerFreeLength = 3f;
        private const float KitchenHoverScale = 1.06f;

        private static readonly Color KitchenPointerIdle = new Color(1f, 0.25f, 0.2f);
        private static readonly Color KitchenPointerPanel = new Color(1f, 1f, 1f);
        private static readonly Color KitchenPointerHover = new Color(0.3f, 0.9f, 1f);
        private static readonly Color KitchenPointerPressed = new Color(1f, 0.85f, 0.2f);

        private sealed class KitchenPointer
        {
            public LineRenderer line;
            public Transform dot;
            public Renderer dotRenderer;
            public Button hovered;
            public Vector3 hoveredScale;
        }

        private sealed class SavedXriLine
        {
            public XRInteractorLineVisual visual;
            public LineRenderer line;
            public bool visualEnabled;
            public bool lineEnabled;
        }

        private readonly KitchenPointer[] kitchenPointers = new KitchenPointer[2];
        private readonly List<XRRayInteractor> kitchenControllerRays = new List<XRRayInteractor>();
        private readonly Dictionary<XRRayInteractor, SavedXriLine> savedXriLines =
            new Dictionary<XRRayInteractor, SavedXriLine>();
        private float nextKitchenRayInteractorScan;

        /// <summary>주방 안에서 매 프레임 호출합니다. 밖에서는 아무것도 하지 않고, 나올 때 원상복구합니다.</summary>
        private void UpdateKitchenControllerPointers()
        {
            if (!inKitchenView)
            {
                RestoreKitchenControllerPointers();
                return;
            }

            if (Time.time >= nextKitchenRayInteractorScan)
            {
                nextKitchenRayInteractorScan = Time.time + 0.5f;
                kitchenControllerRays.Clear();
                foreach (XRRayInteractor interactor in FindObjectsByType<XRRayInteractor>(
                             FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    // 순간이동용 인터랙터는 UI 상호작용이 꺼져 있어 제외합니다.
                    if (interactor.enableUIInteraction) kitchenControllerRays.Add(interactor);
                }
            }

            bool[] drawn = new bool[2];
            foreach (XRRayInteractor interactor in kitchenControllerRays)
            {
                // 맨손이 추적되면 HandTrackingRayGate 가 이 인터랙터를 꺼 둡니다. 그때는 핸드 포인터가 담당합니다.
                if (interactor == null || !interactor.enabled || !interactor.gameObject.activeInHierarchy) continue;

                bool isLeft = IsKitchenLeftHand(interactor.transform);
                int hand = isLeft ? 0 : 1;
                if (drawn[hand]) continue;
                drawn[hand] = true;

                HideXriLine(interactor);

                Transform origin = interactor.rayOriginTransform != null
                    ? interactor.rayOriginTransform
                    : interactor.transform;
                Ray ray = new Ray(origin.position, origin.forward);

                bool hit = TryGetKitchenPointerHit(ray, out float distance, out Button button);
                bool pressed = ReadKitchenTrigger(isLeft ? XRNode.LeftHand : XRNode.RightHand);
                DrawKitchenPointer(hand, ray, hit ? distance : KitchenPointerFreeLength, hit, button, pressed);
            }

            for (int hand = 0; hand < 2; hand++)
            {
                if (!drawn[hand]) HideKitchenPointer(hand);
            }
        }

        /// <summary>레이가 닿는 가장 가까운 주방 패널과 그 위의 버튼을 찾습니다.</summary>
        private bool TryGetKitchenPointerHit(Ray ray, out float distance, out Button button)
        {
            distance = float.MaxValue;
            button = null;
            bool any = false;

            foreach (GameObject canvasObject in new[]
                     { kitchenTicketObject, kitchenPromptObject, earlyStopButtonObject, revenueDashboardObject })
            {
                if (canvasObject == null || !canvasObject.activeInHierarchy) continue;

                RectTransform rect = canvasObject.transform as RectTransform;
                if (rect == null) continue;

                Plane plane = new Plane(rect.forward, rect.position);
                if (!plane.Raycast(ray, out float d) || d > KitchenRayMaxDistance || d >= distance) continue;

                Vector3 local = rect.InverseTransformPoint(ray.GetPoint(d));
                if (!rect.rect.Contains(new Vector2(local.x, local.y))) continue;

                distance = d;
                any = true;
                // 매출 패널은 눌 수 없지만 레이는 막아 줍니다.
                button = canvasObject == revenueDashboardObject
                    ? null
                    : FindKitchenButtonOnRay(canvasObject, ray);
            }

            return any;
        }

        private void DrawKitchenPointer(
            int hand, Ray ray, float length, bool hitPanel, Button button, bool pressed)
        {
            KitchenPointer pointer = GetKitchenPointer(hand);

            Color color = pressed ? KitchenPointerPressed
                : button != null ? KitchenPointerHover
                : hitPanel ? KitchenPointerPanel
                : KitchenPointerIdle;

            pointer.line.gameObject.SetActive(true);
            pointer.line.gameObject.layer = kitchenUiLayer;
            pointer.line.SetPosition(0, ray.origin);
            pointer.line.SetPosition(1, ray.GetPoint(length));
            pointer.line.startColor = color;
            pointer.line.endColor = color;

            pointer.dot.gameObject.SetActive(hitPanel);
            if (hitPanel)
            {
                pointer.dot.gameObject.layer = kitchenUiLayer;
                pointer.dot.position = ray.GetPoint(length);
                pointer.dot.localScale = Vector3.one * (pressed ? 0.018f : 0.012f);
                pointer.dotRenderer.material.color = color;
            }

            SetKitchenHover(pointer, button);
        }

        /// <summary>버튼 위에 있으면 버튼을 살짝 키워서 "닿았다"는 것을 눈에 띄게 합니다.</summary>
        private static void SetKitchenHover(KitchenPointer pointer, Button button)
        {
            if (pointer.hovered == button) return;

            if (pointer.hovered != null) pointer.hovered.transform.localScale = pointer.hoveredScale;

            pointer.hovered = button;
            if (button != null)
            {
                pointer.hoveredScale = button.transform.localScale;
                button.transform.localScale = pointer.hoveredScale * KitchenHoverScale;
            }
        }

        private KitchenPointer GetKitchenPointer(int hand)
        {
            if (kitchenPointers[hand] != null && kitchenPointers[hand].line != null)
                return kitchenPointers[hand];

            KitchenPointer pointer = new KitchenPointer();

            GameObject lineObject = new GameObject(hand == 0 ? "KitchenPointerLine_Left" : "KitchenPointerLine_Right");
            pointer.line = lineObject.AddComponent<LineRenderer>();
            pointer.line.useWorldSpace = true;
            pointer.line.positionCount = 2;
            pointer.line.startWidth = KitchenPointerWidth;
            pointer.line.endWidth = KitchenPointerWidth;
            pointer.line.numCapVertices = 4;
            pointer.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pointer.line.receiveShadows = false;
            Shader flat = Shader.Find("Sprites/Default");
            if (flat != null) pointer.line.material = new Material(flat);

            GameObject dotObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dotObject.name = hand == 0 ? "KitchenPointerDot_Left" : "KitchenPointerDot_Right";
            Collider collider = dotObject.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            pointer.dot = dotObject.transform;
            pointer.dotRenderer = dotObject.GetComponent<Renderer>();
            pointer.dotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (flat != null) pointer.dotRenderer.material = new Material(flat);

            kitchenPointers[hand] = pointer;
            return pointer;
        }

        private void HideKitchenPointer(int hand)
        {
            KitchenPointer pointer = kitchenPointers[hand];
            if (pointer == null) return;

            SetKitchenHover(pointer, null);
            if (pointer.line != null) pointer.line.gameObject.SetActive(false);
            if (pointer.dot != null) pointer.dot.gameObject.SetActive(false);
        }

        /// <summary>기본 XR 레이 선을 끕니다. 끄기 전의 상태는 기억해 두었다가 주방에서 나올 때 되돌립니다.</summary>
        private void HideXriLine(XRRayInteractor interactor)
        {
            if (!savedXriLines.TryGetValue(interactor, out SavedXriLine saved))
            {
                saved = new SavedXriLine
                {
                    visual = interactor.GetComponent<XRInteractorLineVisual>(),
                    line = interactor.GetComponent<LineRenderer>()
                };
                saved.visualEnabled = saved.visual != null && saved.visual.enabled;
                saved.lineEnabled = saved.line != null && saved.line.enabled;
                savedXriLines[interactor] = saved;
            }

            // 다른 스크립트가 다시 켜 두어도 주방 안에서는 계속 끕니다.
            if (saved.visual != null) saved.visual.enabled = false;
            if (saved.line != null) saved.line.enabled = false;
        }

        private void RestoreKitchenControllerPointers()
        {
            if (savedXriLines.Count == 0 && kitchenPointers[0] == null && kitchenPointers[1] == null) return;

            for (int hand = 0; hand < 2; hand++) HideKitchenPointer(hand);

            foreach (KeyValuePair<XRRayInteractor, SavedXriLine> pair in savedXriLines)
            {
                SavedXriLine saved = pair.Value;
                if (saved.visual != null) saved.visual.enabled = saved.visualEnabled;
                if (saved.line != null) saved.line.enabled = saved.lineEnabled;
            }

            savedXriLines.Clear();
        }
    }
}
