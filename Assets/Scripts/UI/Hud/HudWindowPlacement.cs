using Oculus.Interaction;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Simulation
{
    /// <summary>
    /// HUD 창 하나의 자리·크기를 맡습니다(2026-11-23, Meta Horizon OS 창 방식). 지금은 결과 보고서 창에 씁니다.
    ///
    /// 배치 방식(설정 창 '창 배치', HudPlacement)
    /// - 직접 놓기: 처음 뜬 자리(또는 이동 막대로 옮긴 자리)에 그대로 있습니다.
    /// - 따라오기: 몸을 크게 돌리거나 자리를 옮기면 천천히 앞으로 옵니다(HudBodyFollow). 옮긴 자리는 '몸 기준 자리'로 기억합니다.
    ///
    /// 이동 막대(창 아래): 레이로 잡고(손 집기·컨트롤러 트리거) 움직이면 셀카봉처럼 레이 끝(잡은 거리)에 창이 붙어 움직입니다.
    /// 잡은 점은 늘 레이 위에 있어 포인터가 막대에서 떨어지지 않습니다.
    /// - 잡은 채 손(컨트롤러)을 몸 쪽으로 당기면 다가오고, 밀면 멀어집니다(손 움직임의 3배). 스틱 위아래·마우스 휠로도 밀고 당깁니다.
    /// - 창은 늘 나를 바라보고, 눈높이 기준 위아래 30도까지는 똑바로 서 있다가 그 뒤 기울어 머리 위·아래(90도)에서 눕습니다.
    /// 거리와 크기: 0.7~2.5m 사이에서는 멀어질수록 창이 커져 눈에 보이는 크기(글자 크기)가 그대로입니다.
    /// 그보다 가깝거나 멀면 크기는 그대로 두고 자리만 움직입니다. 실제 한계는 0.4~4m 입니다.
    /// 모서리 손잡이(네 꼭짓점): 잡고 창 가운데에서 멀어지거나 가까워지면 크기가 기본의 70~130% 로 바뀝니다.
    /// 화면 다시 맞추기(Meta 버튼 길게 = 리센터): 지금 보는 방향의 기본 자리·기본 크기로 돌아옵니다.
    ///
    /// 창은 리그 루트 아래에 두어 스틱 이동·텔레포트·스냅 회전 때 같이 움직입니다. 창은 항상 기준 머리 위치를 바라봅니다.
    /// </summary>
    public sealed class HudWindowPlacement : MonoBehaviour
    {
        public const float MinDistance = 0.4f;
        public const float MaxDistance = 4f;
        public const float ScaleNear = 0.7f;
        public const float ScaleFar = 2.5f;
        public const float MinUserScale = 0.7f;
        public const float MaxUserScale = 1.3f;
        private const float PushGain = 3f;
        private const float StickSpeed = 1.5f;
        private const float WheelSpeed = 0.002f;
        /// <summary>잡은 뒤 이만큼(m) 움직이기 전에는 창을 옮기지 않습니다(집는 순간 레이 튐 무시).</summary>
        private const float MoveDeadZone = 0.015f;

        private HudWindow window;
        private float defaultDistance;
        private float defaultDrop;
        private float baseScale;

        private readonly HudBodyFollow follow = new HudBodyFollow();
        // 기준(리그 안 좌표): 머리 위치와 좌우 방향. 창 자리는 이 기준에서 본 offset 으로 기억합니다.
        private Vector3 framePosition;
        private float frameYaw;
        private Vector3 offset;
        private float userScale = 1f;
        private bool hasFrame;
        private bool recenterRequested;
        private bool wasFollow;

        private HudWindowHandle activeHandle;
        private bool dragging;
        private bool resizing;
        private RayInteractor dragInteractor;
        private bool dragMouse;
        private float grabDistance;
        private float startExtension;
        private Vector3 grabStartHit;
        private Vector3 grabLocalPoint;
        private bool moveUnlocked;
        private float resizeStartScale;
        private float resizeStartRadius;

        /// <summary>창에 붙입니다. distance·drop: 기본 자리(머리 앞 거리, 눈보다 아래), scale: 기본 거리에서의 창 배율.</summary>
        public static HudWindowPlacement Attach(HudWindow window, float distance, float drop, float scale)
        {
            HudWindowPlacement placement = window.gameObject.AddComponent<HudWindowPlacement>();
            placement.window = window;
            placement.defaultDistance = distance;
            placement.defaultDrop = drop;
            placement.baseScale = scale;

            HudWindowHandle.Add(window.AddMoveBarHitArea(), placement, window, window.MoveBar, false);
            foreach (UnityEngine.UI.Image corner in window.AddCornerHandles())
                HudWindowHandle.Add(corner.gameObject, placement, window, corner, true);

            if (OVRManager.display != null) OVRManager.display.RecenteredPose += placement.RequestRecenter;
            return placement;
        }

        private void OnDestroy()
        {
            if (OVRManager.display != null) OVRManager.display.RecenteredPose -= RequestRecenter;
        }

        /// <summary>기본 자리·기본 크기로 되돌립니다(화면 다시 맞추기).</summary>
        public void RequestRecenter()
        {
            recenterRequested = true;
        }

        private void LateUpdate()
        {
            Camera head = Camera.main;
            if (head == null) return;
            Transform rigRoot = head.transform.root;
            if (transform.parent != rigRoot) transform.SetParent(rigRoot, false);

            // 처음 자리 잡기: 헤드셋 추적이 시작되고(머리가 리그 기본 자리를 벗어남) 헤드셋을 쓴 채 앞을 볼 때 확정합니다.
            // 그 전에는 매 프레임 기본 자리로 다시 놓아 둡니다(2026-11-23 헤드셋: 추적 전 기본 높이 1.0m 로 고정돼 창이 아래에 뜨던 문제).
            if (!hasFrame || recenterRequested)
            {
                SnapFrameToHead(rigRoot, head.transform);
                offset = Vector3.forward * defaultDistance + Vector3.down * defaultDrop;
                userScale = 1f;
                follow.Update(rigRoot, head.transform, true);
                recenterRequested = false;
                hasFrame = HeadReadyToPlace(head.transform);
            }

            bool followMode = HudPlacement.Follow;
            if (followMode && !wasFollow) follow.Update(rigRoot, head.transform, true);
            wasFollow = followMode;

            if (dragging || resizing)
            {
                UpdateDrag(head.transform, rigRoot);
            }
            else if (followMode)
            {
                follow.Update(rigRoot, head.transform, false);
                framePosition = follow.AnchorPosition;
                frameYaw = follow.AnchorRotation.eulerAngles.y;
            }

            Apply();
        }

        private void Apply()
        {
            Quaternion frameRotation = Quaternion.Euler(0f, frameYaw, 0f);
            Vector3 away = frameRotation * offset;
            transform.localPosition = framePosition + away;
            if (away.sqrMagnitude > 0.0001f)
            {
                // 좌우는 늘 나를 바라봅니다. 위아래는 Meta Horizon OS 처럼 눈높이 기준 30도까지는 똑바로 선 채 평행하게 움직이고,
                // 그보다 위·아래로 가면 기울기 시작해 머리 바로 위·아래(90도)에서 완전히 눕습니다(2026-11-23).
                float tilt = TiltForElevation(Pitch(away));
                transform.localRotation = Quaternion.Euler(-tilt, Yaw(away), 0f);
            }
            transform.localScale = Vector3.one * (baseScale * userScale * DistanceFactor(away.magnitude));
        }

        /// <summary>0.7~2.5m 사이에서는 거리에 비례해 키워 눈에 보이는 크기를 유지하고, 그 밖에서는 크기를 고정합니다.</summary>
        private float DistanceFactor(float distance)
        {
            return Mathf.Clamp(distance, ScaleNear, ScaleFar) / defaultDistance;
        }

        private void SnapFrameToHead(Transform rigRoot, Transform head)
        {
            framePosition = rigRoot.InverseTransformPoint(head.position);
            Vector3 forward = rigRoot.InverseTransformDirection(head.forward);
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f) frameYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        // ───────────── 잡기 ─────────────

        public void BeginDrag(HudWindowHandle handle, bool resize)
        {
            if (activeHandle != null && activeHandle != handle) activeHandle.Released();
            activeHandle = handle;
            dragInteractor = FindSelectingInteractor();
            dragMouse = dragInteractor == null && !XRSettings.isDeviceActive;
            if (!TryGetRay(out Ray ray))
            {
                // 헤드셋인데 잡은 레이를 아직 못 찾았으면 다음 프레임에 다시 찾습니다.
                dragging = !resize;
                resizing = resize;
                grabDistance = -1f;
                resizeStartRadius = 0f;
                return;
            }

            StartFromRay(ray, resize);
        }

        private void StartFromRay(Ray ray, bool resize)
        {
            Camera head = Camera.main;
            Transform rigRoot = head != null ? head.transform.root : transform.parent;

            // 잡는 순간에는 기준·방향·크기를 바꾸지 않습니다(2026-11-23 헤드셋: 잡자마자 창이 탁 움직이던 문제).
            Plane plane = new Plane(transform.forward, transform.position);
            float enter = plane.Raycast(ray, out float hitDistance)
                ? hitDistance
                : Vector3.Distance(ray.origin, transform.position);
            Vector3 hit = ray.GetPoint(enter);

            dragging = !resize;
            resizing = resize;
            if (resize)
            {
                resizeStartScale = userScale;
                resizeStartRadius = Mathf.Max(0.01f, Vector3.Distance(hit, transform.position));
            }
            else
            {
                startExtension = head != null ? Vector3.Distance(ray.origin, head.transform.position) : 0f;
                grabStartHit = rigRoot.InverseTransformPoint(hit);
                // 셀카봉: 손(레이 시작점)에서 잡은 점까지의 거리가 봉 길이, 잡은 점은 창 안 좌표로 기억합니다.
                grabDistance = Mathf.Max(0.05f, enter);
                grabLocalPoint = transform.InverseTransformPoint(hit);
                moveUnlocked = false;
            }
        }

        public void EndDrag(HudWindowHandle handle)
        {
            if (handle != null && handle != activeHandle) return;
            dragging = false;
            resizing = false;
            dragInteractor = null;
            if (activeHandle != null) activeHandle.Released();
            activeHandle = null;
        }

        private void UpdateDrag(Transform head, Transform rigRoot)
        {
            if (dragInteractor == null && !dragMouse) dragInteractor = FindSelectingInteractor();
            bool released = dragMouse ? !MouseHeld() : dragInteractor == null || dragInteractor.State != InteractorState.Select;
            if (released || !TryGetRay(out Ray ray))
            {
                EndDrag(activeHandle);
                return;
            }

            if (dragging && grabDistance < 0f || resizing && resizeStartRadius <= 0f)
            {
                StartFromRay(ray, resizing);
                return;
            }

            if (resizing)
            {
                Plane plane = new Plane(transform.forward, transform.position);
                if (!plane.Raycast(ray, out float enter)) return;
                float cornerRadius = Vector3.Distance(ray.GetPoint(enter), transform.position);
                userScale = Mathf.Clamp(resizeStartScale * cornerRadius / resizeStartRadius, MinUserScale, MaxUserScale);
                return;
            }

            // 셀카봉 방식(2026-11-23, Meta Horizon OS 느낌): 잡은 손에 봉을 쥐고 그 끝에 창이 달린 것처럼 움직입니다.
            // 잡은 점은 늘 레이 끝(봉 길이)에 있어 포인터가 바에서 떨어지지 않습니다. 손을 돌리거나 팔을 휘두르면 창이 같이 따라옵니다.
            // 밀고 당기기(손을 몸에서 뻗은 만큼 3배 + 스틱·휠)는 봉 길이를 바꿉니다.
            grabDistance += PushPullInput() * Time.deltaTime;
            float extension = Vector3.Distance(ray.origin, head.position);
            float stick = Mathf.Clamp(grabDistance + (extension - startExtension) * PushGain, 0.05f, MaxDistance);
            Vector3 hitWorld = ray.GetPoint(stick);
            Vector3 hitLocal = rigRoot.InverseTransformPoint(hitWorld);

            // 집는 순간 손 레이가 살짝 튀므로, 잡은 점이 1.5cm 넘게 움직인 뒤부터 움직입니다.
            // 그 순간 창은 그대로 두고 잡은 점만 지금 레이 끝으로 다시 잡아 튀지 않게 합니다.
            if (!moveUnlocked)
            {
                if (Vector3.Distance(hitLocal, grabStartHit) < MoveDeadZone) return;
                moveUnlocked = true;
                grabLocalPoint = transform.InverseTransformPoint(hitWorld);
                return;
            }

            // 창의 방향(나를 바라봄 + 30도 기울기 규칙)과 크기(거리)를 먼저 정하고, 잡은 점이 정확히 레이 끝에 오도록 창 가운데를 계산합니다.
            // 방향·크기가 가운데 위치에 따라 바뀌므로 두 번 맞춥니다.
            Vector3 center = transform.localPosition;
            for (int i = 0; i < 2; i++)
            {
                Vector3 toCenter = center - framePosition;
                Quaternion rotation = Quaternion.Euler(-TiltForElevation(Pitch(toCenter)), Yaw(toCenter), 0f);
                float scale = baseScale * userScale * DistanceFactor(toCenter.magnitude);
                center = hitLocal - rotation * (grabLocalPoint * scale);
            }

            Vector3 away = center - framePosition;
            float length = Mathf.Clamp(away.magnitude, MinDistance, MaxDistance);
            if (away.sqrMagnitude > 0.0001f) away = away.normalized * length;
            offset = Quaternion.Inverse(Quaternion.Euler(0f, frameYaw, 0f)) * away;
        }

        /// <summary>눈높이 기준 높이각(도) → 창 기울기(도). 30도까지 0, 그 뒤 90도에서 90.</summary>
        private static float TiltForElevation(float elevation)
        {
            const float flatUntil = 30f;
            float magnitude = Mathf.Abs(elevation);
            if (magnitude <= flatUntil) return 0f;
            return Mathf.Sign(elevation) * Mathf.Min(90f, (magnitude - flatUntil) / (90f - flatUntil) * 90f);
        }

        private static float Yaw(Vector3 v)
        {
            return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        }

        private static float Pitch(Vector3 v)
        {
            float length = v.magnitude;
            return length < 0.0001f ? 0f : Mathf.Asin(Mathf.Clamp(v.y / length, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private float PushPullInput()
        {
            float value = 0f;
            if (XRSettings.isDeviceActive)
            {
                value += OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick).y;
                value += OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick).y;
                value *= StickSpeed;
            }
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) value += Mouse.current.scroll.ReadValue().y * WheelSpeed / Mathf.Max(0.001f, Time.deltaTime);
#endif
            return value;
        }

        /// <summary>
        /// 지금 집고(Select) 있는 레이 중에서 잡은 손잡이에 가장 가까이 닿는 레이를 찾습니다.
        /// 예전에는 레이의 선택 대상(SelectedInteractable)이 이 창인지로 찾았는데, 헤드셋에서 찾지 못해 잡자마자 놓였습니다(2026-11-23).
        /// </summary>
        private RayInteractor FindSelectingInteractor()
        {
            Vector3 target = activeHandle != null ? activeHandle.transform.position : transform.position;
            Plane plane = new Plane(transform.forward, transform.position);
            RayInteractor best = null;
            float bestDistance = float.MaxValue;
            foreach (RayInteractor interactor in FindObjectsByType<RayInteractor>(FindObjectsSortMode.None))
            {
                if (interactor.State != InteractorState.Select) continue;
                Ray ray = interactor.Ray;
                if (!plane.Raycast(ray, out float enter)) continue;
                float distance = Vector3.Distance(ray.GetPoint(enter), target);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = interactor;
            }

            return best;
        }

        /// <summary>창 자리를 확정해도 되는지: 헤드셋이 없으면 바로, 있으면 추적 시작·착용·앞을 봄(위아래 50도 이내).</summary>
        private static bool HeadReadyToPlace(Transform head)
        {
            // 씬을 불러온 직후에는 XR 이 아직 켜지기 전이라 PC 로 잘못 보고 추적 전 리그 원점(바닥)에 확정했습니다(2026-11-23 헤드셋: 창 0.95m, 머리 2.17m).
            // HybridVRUIBootstrap 이 XR 켜기·씬 구성을 끝낸 뒤에만 판단합니다.
            if (!HybridVRUIBootstrap.IsSceneConfigured) return false;
            if (!XRSettings.isDeviceActive) return true;
            bool tracked = head.localPosition.sqrMagnitude > 0.000001f;
            bool worn = OVRManager.instance == null || OVRManager.instance.isUserPresent;
            float pitch = Mathf.Abs(Mathf.Asin(Mathf.Clamp(head.forward.y, -1f, 1f)) * Mathf.Rad2Deg);
            return tracked && worn && pitch < 50f;
        }

        private bool TryGetRay(out Ray ray)
        {
            if (dragInteractor != null)
            {
                ray = dragInteractor.Ray;
                return true;
            }

            ray = default;
            if (!dragMouse) return false;
            Camera camera = Camera.main;
            if (camera == null) return false;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null) return false;
            ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
#else
            ray = camera.ScreenPointToRay(Input.mousePosition);
#endif
            return true;
        }

        private static bool MouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
            return Input.GetMouseButton(0);
#endif
        }
    }
}
