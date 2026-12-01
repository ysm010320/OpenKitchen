using Oculus.Interaction;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Simulation
{
    /// <summary>
    /// HUD 창 하나의 자리·크기를 맡습니다(2026-11-23, Meta Horizon OS 창 방식).
    /// 결과 보고서 창과 시뮬레이션 상태 창(운영 현황·매출·키오스크 주문·주방 주문 내역판, 2026-11-28)에 씁니다.
    /// 위저드 창 묶음(AttachGroup, 2026-11-28)에도 씁니다: 이동 막대 하나로 세 창을 함께 옮기고, 늘 직접 놓기입니다.
    ///
    /// 배치 방식(설정 창 '창 배치', HudPlacement)
    /// - 직접 놓기: 월드 공간에 고정(2026-11-28). 걷기·스틱 이동·텔레포트·스냅 회전을 해도 놓인 자리에 그대로 있습니다.
    ///   거리 한계는 0.4~4m 입니다.
    /// - 따라오기: 옮긴 자리를 '몸 기준 자리'로 기억하고, 몸을 크게 돌리거나(65도) 자리를 옮기면(25cm) 좌우만 천천히
    ///   따라옵니다(HudBodyFollow). 자리는 거리 0.5~2m, 좌우 60도, 위 30도·아래 45도 안으로 제한합니다.
    ///   직접 놓기에서 따라오기로 바꾸면 지금 자리를 몸 기준 자리로 바꾸고, 제한 밖이면 처음 기본 자리로 보냅니다(2026-11-29).
    /// - 창 배치 초기화(HudPlacement.RequestReset)·화면 다시 맞추기: 지금 보는 방향의 처음 기본 자리·기본 크기로 돌아옵니다.
    /// - 주방(전체 패스스루) 안에서는 설정과 상관없이 늘 직접 놓기입니다(2026-11-29). 월드가 아니라 리그(추적 공간 = 현실 방) 기준으로
    ///   고정해, 식당에서 스틱 이동·회전을 하고 돌아와도 현실 주방 벽에 붙인 자리에 그대로 있습니다.
    /// - 식당·주방(전체 패스스루) 자리 따로(2026-11-29): 주방에 들어가고 나올 때 각 곳에 놓아 둔 자리·크기로 바꿔 놓습니다.
    ///   처음 들어가는 곳은 지금 보는 방향의 처음 기본 자리입니다. 초기화는 지금 있는 곳의 자리만 되돌립니다.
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
    /// 따라오기에서는 창을 리그 루트 아래에 두어 스틱 이동·텔레포트·스냅 회전 때 같이 움직이고,
    /// 직접 놓기에서는 리그 밖(월드)에 둡니다. 창은 기준 머리 위치를 바라봅니다.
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
        // 따라오기에서 놓을 수 있는 자리(몸 기준, 눈높이·정면 기준, 2026-11-28)
        public const float FollowMinDistance = 0.5f;
        public const float FollowMaxDistance = 2f;
        public const float FollowMaxYaw = 60f;
        public const float FollowMaxUp = 30f;
        public const float FollowMaxDown = 45f;

        private HudWindow window;
        // 기본 자리(기준 머리에서 본 offset: x 오른쪽, y 위, z 앞)와, 그 거리(이 거리에서 창 배율이 baseScale)
        private Vector3 defaultOffset;
        // 주방(패스스루) 안의 기본 자리(2026-11-29). 없으면 식당과 같은 기본 자리를 씁니다.
        private Vector3 kitchenDefaultOffset;
        private bool hasKitchenDefault;

        /// <summary>지금 있는 곳(식당/주방)의 기본 자리.</summary>
        private Vector3 CurrentDefault =>
            HudPlacement.InKitchen && hasKitchenDefault ? kitchenDefaultOffset : defaultOffset;

        /// <summary>주방 안에서 쓸 기본 자리를 따로 정합니다(기준 머리에서 본 offset).</summary>
        public void SetKitchenDefaultOffset(Vector3 kitchenDefault)
        {
            kitchenDefaultOffset = kitchenDefault;
            hasKitchenDefault = true;
        }
        private float defaultDistance;
        private float baseScale;
        // 사용자가 이동 막대나 모서리로 옮기거나 키웠는지.
        private bool userMoved;
        // 배치 방식 설정과 상관없이 늘 직접 놓기(월드 고정)로 둡니다(위저드 창).
        private bool worldOnly;

        // 따라오기 시작 각도는 놓을 수 있는 좌우 한계(60도)보다 크게 둡니다(2026-11-28): 옆에 둔 창을 보려고
        // 고개를 돌렸을 때 창이 따라 움직이지 않게. 설정 창(WristMenu)은 기본 30도 그대로입니다.
        private readonly HudBodyFollow follow = new HudBodyFollow { YawDeadZone = FollowMaxYaw + 5f };
        // 기준(리그 안 좌표): 머리 위치와 좌우 방향. 창 자리는 이 기준에서 본 offset 으로 기억합니다.
        private Vector3 framePosition;
        private float frameYaw;
        private Vector3 offset;
        private float userScale = 1f;
        private bool hasFrame;
        private bool recenterRequested;
        private bool wasFollow;
        // 이번 프레임이 따라오기인지(주방은 늘 직접 놓기). 잡기 계산에서 씁니다.
        private bool currentFollow;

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
            return Attach(window, new Vector3(0f, -drop, distance), scale);
        }

        /// <summary>
        /// 창에 붙입니다(2026-11-28, 시뮬레이션 상태 창처럼 정면이 아닌 자리용).
        /// defaultOffset: 기준 머리에서 본 기본 자리(x 오른쪽, y 위, z 앞, m). scale: 그 거리에서의 창 배율.
        /// </summary>
        public static HudWindowPlacement Attach(HudWindow window, Vector3 defaultOffset, float scale)
        {
            HudWindowPlacement placement = window.gameObject.AddComponent<HudWindowPlacement>();
            placement.window = window;
            placement.defaultOffset = defaultOffset;
            placement.defaultDistance = Mathf.Max(0.1f, defaultOffset.magnitude);
            placement.baseScale = scale;

            HudWindowHandle.Add(window.AddMoveBarHitArea(), placement, window, window.MoveBar, false);
            // 모서리 크기 손잡이는 평소에는 숨고 포인터가 둘레에 오면 보입니다(2026-12-01, 모든 창 통일).
            foreach (UnityEngine.UI.Image corner in window.AddCornerHandles())
            {
                HudWindowHandle handle = HudWindowHandle.Add(corner.gameObject, placement, window, corner, true);
                if (handle != null) handle.SetHideWhenIdle(true);
            }

            placement.Subscribe();
            return placement;
        }

        private void Subscribe()
        {
            if (OVRManager.display != null) OVRManager.display.RecenteredPose += RequestRecenter;
            HudPlacement.ResetRequested += RequestRecenter;
            HudPlacement.KitchenChanged += OnKitchenChanged;
        }

        /// <summary>
        /// HUD 창이 아닌 여러 캔버스 묶음에 붙입니다(2026-11-28, 위저드 창: 오른쪽·왼쪽·재료 창이 함께 움직임).
        /// root 의 가운데가 창 가운데이고, 이동 막대 하나로만 옮깁니다(모서리 크기 조절 없음).
        /// 위저드에는 배치 방식 설정이 없어 늘 직접 놓기(월드 고정)입니다.
        /// </summary>
        public static HudWindowPlacement AttachGroup(GameObject root, Vector3 defaultOffset,
            GameObject moveBarHit, UnityEngine.UI.Graphic moveBarVisual, float scale = 1f)
        {
            HudWindowPlacement placement = root.AddComponent<HudWindowPlacement>();
            placement.defaultOffset = defaultOffset;
            placement.defaultDistance = Mathf.Max(0.1f, defaultOffset.magnitude);
            placement.baseScale = scale;
            placement.worldOnly = true;

            HudWindowHandle.Add(moveBarHit, placement, null, moveBarVisual, false);

            placement.Subscribe();
            return placement;
        }

        /// <summary>
        /// 묶음 창(AttachGroup)에 모서리 크기 손잡이를 붙입니다(2026-12-01, 위저드 창). hitArea 를 잡고 끌면 창 크기가 바뀝니다.
        /// hideWhenIdle 이면 평소에는 안 보이고 포인터가 둘레에 오면 보입니다.
        /// </summary>
        public void AddGroupResizeHandle(GameObject hitArea, UnityEngine.UI.Graphic visual, bool hideWhenIdle)
        {
            HudWindowHandle handle = HudWindowHandle.Add(hitArea, this, null, visual, true);
            if (handle != null) handle.SetHideWhenIdle(hideWhenIdle);
        }

        /// <summary>처음 자리를 확정했는지(헤드셋 추적·착용 확인 뒤).</summary>
        public bool Placed => hasFrame;

        private void OnDestroy()
        {
            if (OVRManager.display != null) OVRManager.display.RecenteredPose -= RequestRecenter;
            HudPlacement.ResetRequested -= RequestRecenter;
            HudPlacement.KitchenChanged -= OnKitchenChanged;
        }

        // ───────────── 식당·주방 자리 따로 기억(2026-11-29) ─────────────

        /// <summary>한 곳(식당 또는 주방)에 놓아 둔 자리·크기입니다. valid 가 false 면 아직 놓은 적 없음(처음 기본 자리).</summary>
        private struct Slot
        {
            public bool valid;
            public Vector3 framePosition;
            public float frameYaw;
            public Vector3 offset;
            public float userScale;
            public bool userMoved;
            public bool follow;
            public Transform space;
        }

        private Slot restaurantSlot;
        private Slot kitchenSlot;

        /// <summary>
        /// 식당 ↔ 주방이 바뀌면 지금 자리를 떠나는 곳 몫으로 넣어 두고, 들어가는 곳에 놓아 둔 자리를 꺼냅니다.
        /// 들어가는 곳에 처음 가는 것이면 지금 보는 방향의 처음 기본 자리에 놓습니다.
        /// </summary>
        private void OnKitchenChanged(bool toKitchen)
        {
            if (dragging || resizing) EndDrag(activeHandle);

            Slot leaving = new Slot
            {
                valid = hasFrame,
                framePosition = framePosition,
                frameYaw = frameYaw,
                offset = offset,
                userScale = userScale,
                userMoved = userMoved,
                follow = wasFollow,
                space = transform.parent
            };
            if (toKitchen) restaurantSlot = leaving;
            else kitchenSlot = leaving;

            Slot entering = toKitchen ? kitchenSlot : restaurantSlot;
            recenterRequested = false;
            if (!entering.valid)
            {
                // 다음 LateUpdate 에서 지금 머리 기준의 처음 기본 자리·크기로 놓습니다.
                hasFrame = false;
                return;
            }

            framePosition = entering.framePosition;
            frameYaw = entering.frameYaw;
            offset = entering.offset;
            userScale = entering.userScale;
            userMoved = entering.userMoved;
            wasFollow = entering.follow;
            hasFrame = true;
            // 놓아 둔 기준 공간(따라오기 = 리그, 직접 놓기 = 월드)으로 되돌려 그 자리에 놓습니다.
            // 그 사이 배치 방식을 바꿨다면 다음 LateUpdate 가 이 자리를 이어받아 바꿉니다.
            transform.SetParent(entering.space, false);
            // 따라오기 자리는 몸 기준이라, 기준을 지금 몸으로 맞춰 바로 내 앞(놓아 둔 몸 기준 자리)에 둡니다.
            Camera head = Camera.main;
            if (entering.follow && entering.space != null && head != null)
            {
                follow.Update(entering.space, head.transform, true);
                framePosition = follow.AnchorPosition;
                frameYaw = follow.AnchorRotation.eulerAngles.y;
            }
            Apply();
        }

        /// <summary>기본 자리·기본 크기로 되돌립니다(화면 다시 맞추기).</summary>
        public void RequestRecenter()
        {
            recenterRequested = true;
        }


        /// <summary>
        /// 다른 창과 겹치는지 알려 주는 검사(2026-11-29, 상태 창). 겹치는 창들의 비트를 돌려줍니다.
        /// 있으면 옮기거나 키울 때 새로 다른 창에 닿는 움직임은 그 프레임만큼 되돌려, 닿은 자리에서 멈춥니다.
        /// 이미 놓인 다른 창은 밀어내지 않습니다.
        /// </summary>
        public System.Func<HudWindowPlacement, int> OverlapCheck;

        /// <summary>지금 이동 막대나 모서리로 잡고 있는지.</summary>
        public bool IsManipulated => dragging || resizing;

        /// <summary>지금 자리(기준 머리에서 본 offset)입니다.</summary>
        public Vector3 Offset => offset;

        /// <summary>사용자가 이동 막대나 모서리로 옮기거나 키웠는지.</summary>
        public bool UserMoved => userMoved;

        private void LateUpdate()
        {
            Camera head = Camera.main;
            if (head == null) return;
            Transform rigRoot = head.transform.root;
            // 주방(패스스루)에서는 설정과 상관없이 직접 놓기입니다(2026-11-29): 현실 주방 벽 등에 붙여 두는 용도.
            bool followMode = !worldOnly && HudPlacement.Follow && !HudPlacement.InKitchen;
            currentFollow = followMode;
            // 기준 공간: 따라오기는 리그 안(이동·회전 때 같이 움직임), 직접 놓기는 월드(그 자리에 고정).
            // 주방(패스스루) 직접 놓기는 리그 안에 고정합니다(2026-11-29): 패스스루로 보이는 현실 주방은 리그(추적 공간)에 붙어 있어,
            // 식당에서 스틱 이동·회전으로 리그가 움직여도 현실 주방 벽에 붙인 창이 그 벽에 그대로 있게. 주방 안에서는 이동하지 않으므로
            // 창은 현실 방 기준 그 자리에 고정된 것처럼 보입니다. (월드에 두면 식당에서 돌고 다시 들어왔을 때 창이 등 뒤나 멀리 있었음)
            bool rigAnchored = followMode || (HudPlacement.InKitchen && !worldOnly);
            Transform space = rigAnchored ? rigRoot : null;
            bool modeChanged = hasFrame && followMode != wasFollow;
            Vector3 worldBefore = transform.position;
            if (transform.parent != space) transform.SetParent(space, true);

            // 처음 자리 잡기: 헤드셋 추적이 시작되고(머리가 리그 기본 자리를 벗어남) 헤드셋을 쓴 채 앞을 볼 때 확정합니다.
            // 그 전에는 매 프레임 기본 자리로 다시 놓아 둡니다(2026-11-23 헤드셋: 추적 전 기본 높이 1.0m 로 고정돼 창이 아래에 뜨던 문제).
            if (!hasFrame || recenterRequested)
            {
                SnapFrameToHead(space, head.transform);
                offset = CurrentDefault;
                moving = false;
                userScale = 1f;
                userMoved = false;
                follow.Update(rigRoot, head.transform, true);
                recenterRequested = false;
                hasFrame = HeadReadyToPlace(head.transform);
            }
            else if (modeChanged)
            {
                SwitchMode(followMode, rigRoot, head.transform, worldBefore);
            }
            wasFollow = followMode;

            if (dragging || resizing)
            {
                // 다른 창에 막히기: 움직이기 전 겹침을 재 두고, 움직인 뒤 새로 겹치는 창이 생기면 이번 프레임 움직임을 되돌립니다.
                // (이미 겹쳐 있던 창과는 떨어지는 쪽으로 움직일 수 있게, 새로 생긴 겹침만 막습니다.)
                Vector3 offsetBefore = offset;
                float scaleBefore = userScale;
                bool movedBefore = userMoved;
                int overlapBefore = OverlapCheck != null ? OverlapCheck(this) : 0;
                UpdateDrag(head.transform, space);
                if (OverlapCheck != null && (dragging || resizing))
                {
                    Apply();
                    if ((OverlapCheck(this) & ~overlapBefore) != 0)
                    {
                        offset = offsetBefore;
                        userScale = scaleBefore;
                        userMoved = movedBefore;
                    }
                }
            }
            else if (followMode)
            {
                follow.Update(rigRoot, head.transform, false);
                framePosition = follow.AnchorPosition;
                frameYaw = follow.AnchorRotation.eulerAngles.y;
            }

            if (moving)
            {
                // 기본 자리로 부드럽게 옮기는 중(MoveDefaultTo). 잡거나 다시 맞추면 그만둡니다.
                if (dragging || resizing || !hasFrame)
                {
                    moving = false;
                }
                else
                {
                    moveTime += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(moveTime / Mathf.Max(0.01f, moveDuration));
                    offset = Vector3.Slerp(moveFrom, moveTo, Mathf.SmoothStep(0f, 1f, t));
                    if (t >= 1f) moving = false;
                }
            }

            Apply();
        }

        // ───────────── 창 모양 옵션(2026-11-29, 메인메뉴 독서대 창) ─────────────

        /// <summary>
        /// true 면 위아래 어디에 있든 창이 눈을 정면으로 바라봅니다(독서대처럼 아래에 두면 그만큼 뒤로 눕습니다).
        /// false(기본)면 Meta Horizon OS 처럼 눈높이 위아래 30도까지는 똑바로 섭니다.
        /// </summary>
        public bool FaceHead;

        /// <summary>false 면 거리에 따라 창 크기를 바꾸지 않습니다(가까이 두고 손으로 누르는 창).</summary>
        public bool ScaleWithDistance = true;

        private bool moving;
        private float moveTime;
        private float moveDuration;
        private Vector3 moveFrom;
        private Vector3 moveTo;

        /// <summary>
        /// 기본 자리를 바꾸고, 사용자가 옮기지 않은 창이면 지금 자리에서 새 기본 자리로 seconds 동안 부드럽게 옮깁니다
        /// (메인메뉴 인트로가 끝나면 정면 → 독서대 자리). 화면 다시 맞추기·창 배치 초기화도 새 기본 자리로 갑니다.
        /// </summary>
        public void MoveDefaultTo(Vector3 newDefault, float seconds)
        {
            defaultOffset = newDefault;
            if (!hasFrame || userMoved) return;
            moveFrom = offset;
            moveTo = newDefault;
            moveTime = 0f;
            moveDuration = seconds;
            moving = true;
        }

        /// <summary>
        /// 창이 지금 보이는 자리에서 출발해, 지금 머리 기준의 기본 자리로 seconds 동안 부드럽게 옮깁니다
        /// (메인메뉴: 창에서 너무 멀어지면 창이 따라옴). 옮긴 창도 기본 자리로 돌아갑니다.
        /// </summary>
        public void GlideToDefault(float seconds)
        {
            Camera head = Camera.main;
            if (!hasFrame || head == null || dragging || resizing) return;
            Transform space = transform.parent;
            Vector3 windowLocal = ToSpace(space, transform.position);
            SnapFrameToHead(space, head.transform);
            offset = Quaternion.Inverse(Quaternion.Euler(0f, frameYaw, 0f)) * (windowLocal - framePosition);
            userMoved = false;
            moveFrom = offset;
            moveTo = CurrentDefault;
            moveTime = 0f;
            moveDuration = seconds;
            moving = true;
        }

        /// <summary>기본 자리로 옮기는 중인지(MoveDefaultTo / GlideToDefault).</summary>
        public bool IsGliding => moving;

        /// <summary>창 기울기(도). FaceHead 면 눈을 정면으로, 아니면 30도까지 똑바로.</summary>
        private float WindowTilt(Vector3 away)
        {
            float elevation = Pitch(away);
            return FaceHead ? elevation : TiltForElevation(elevation);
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
                float tilt = WindowTilt(away);
                transform.localRotation = Quaternion.Euler(-tilt, Yaw(away), 0f);
            }
            transform.localScale = Vector3.one * (baseScale * userScale * DistanceFactor(away.magnitude));
        }

        /// <summary>0.7~2.5m 사이에서는 거리에 비례해 키워 눈에 보이는 크기를 유지하고, 그 밖에서는 크기를 고정합니다.</summary>
        private float DistanceFactor(float distance)
        {
            if (!ScaleWithDistance) return 1f;
            return Mathf.Clamp(distance, ScaleNear, ScaleFar) / defaultDistance;
        }

        /// <summary>기준(머리 위치·좌우 방향)을 지금 머리로 맞춥니다. space 가 null 이면 월드 좌표.</summary>
        private void SnapFrameToHead(Transform space, Transform head)
        {
            framePosition = ToSpace(space, head.position);
            Vector3 forward = space != null ? space.InverseTransformDirection(head.forward) : head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f) frameYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        private static Vector3 ToSpace(Transform space, Vector3 world)
        {
            return space != null ? space.InverseTransformPoint(world) : world;
        }

        /// <summary>
        /// 배치 방식을 바꿀 때 창이 보이는 자리를 그대로 이어받습니다.
        /// - 따라오기로: 몸 기준 자리로 바꾸고, 제한(거리·좌우·위아래) 밖이면 처음 기본 자리로 보냅니다.
        /// - 직접 놓기로: 지금 머리를 기준으로 월드 자리를 그대로 기억합니다.
        /// </summary>
        private void SwitchMode(bool toFollow, Transform rigRoot, Transform head, Vector3 windowWorld)
        {
            if (toFollow)
            {
                follow.Update(rigRoot, head, true);
                framePosition = follow.AnchorPosition;
                frameYaw = follow.AnchorRotation.eulerAngles.y;
                Vector3 local = rigRoot.InverseTransformPoint(windowWorld) - framePosition;
                Vector3 bodyOffset = Quaternion.Inverse(Quaternion.Euler(0f, frameYaw, 0f)) * local;
                // 제한(거리·좌우·위아래) 밖에 있던 창은 경계로 당기지 않고 처음 기본 자리로 보냅니다(2026-11-29).
                // 경계로 당기면 밖에 있던 창들이 같은 경계에 쌓여 겹쳤습니다.
                if (InFollowLimits(bodyOffset))
                {
                    offset = bodyOffset;
                }
                else
                {
                    offset = CurrentDefault;
                    userMoved = false;
                }
            }
            else
            {
                SnapFrameToHead(null, head);
                offset = Quaternion.Inverse(Quaternion.Euler(0f, frameYaw, 0f)) * (windowWorld - framePosition);
            }
        }

        private static bool InFollowLimits(Vector3 v)
        {
            float distance = v.magnitude;
            if (distance < FollowMinDistance - 0.001f || distance > FollowMaxDistance + 0.001f) return false;
            if (Mathf.Abs(Yaw(v)) > FollowMaxYaw + 0.1f) return false;
            float pitch = Pitch(v);
            return pitch <= FollowMaxUp + 0.1f && pitch >= -FollowMaxDown - 0.1f;
        }

        /// <summary>따라오기 자리 제한: 거리 0.5~2m, 좌우 60도, 위 30도·아래 45도(몸 기준 offset).</summary>
        private static Vector3 ClampFollow(Vector3 v)
        {
            float distance = Mathf.Clamp(v.magnitude, FollowMinDistance, FollowMaxDistance);
            float yaw = v.sqrMagnitude > 0.0001f ? Mathf.Clamp(Yaw(v), -FollowMaxYaw, FollowMaxYaw) : 0f;
            float pitch = Mathf.Clamp(Pitch(v), -FollowMaxDown, FollowMaxUp);
            return Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward * distance;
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
            Transform space = transform.parent;

            // 직접 놓기(월드): 잡는 순간의 머리를 기준으로 다시 잡아, 옮기는 동안 창이 지금의 나를 바라보고
            // 거리 한계도 지금 자리에서 잽니다. 창이 보이는 자리는 그대로입니다.
            if (!currentFollow && head != null)
            {
                Vector3 windowLocal = ToSpace(space, transform.position);
                SnapFrameToHead(space, head.transform);
                offset = Quaternion.Inverse(Quaternion.Euler(0f, frameYaw, 0f)) * (windowLocal - framePosition);
            }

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
                grabStartHit = ToSpace(space, hit);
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

        /// <summary>space: 기준 공간(따라오기는 리그 루트, 직접 놓기는 null = 월드).</summary>
        private void UpdateDrag(Transform head, Transform space)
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
                userMoved = true;
                return;
            }

            // 셀카봉 방식(2026-11-23, Meta Horizon OS 느낌): 잡은 손에 봉을 쥐고 그 끝에 창이 달린 것처럼 움직입니다.
            // 잡은 점은 늘 레이 끝(봉 길이)에 있어 포인터가 바에서 떨어지지 않습니다. 손을 돌리거나 팔을 휘두르면 창이 같이 따라옵니다.
            // 밀고 당기기(손을 몸에서 뻗은 만큼 3배 + 스틱·휠)는 봉 길이를 바꿉니다.
            grabDistance += PushPullInput() * Time.deltaTime;
            float extension = Vector3.Distance(ray.origin, head.position);
            float stick = Mathf.Clamp(grabDistance + (extension - startExtension) * PushGain, 0.05f, MaxDistance);
            Vector3 hitWorld = ray.GetPoint(stick);
            Vector3 hitLocal = ToSpace(space, hitWorld);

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
                Quaternion rotation = Quaternion.Euler(-WindowTilt(toCenter), Yaw(toCenter), 0f);
                float scale = baseScale * userScale * DistanceFactor(toCenter.magnitude);
                center = hitLocal - rotation * (grabLocalPoint * scale);
            }

            Vector3 away = center - framePosition;
            float length = Mathf.Clamp(away.magnitude, MinDistance, MaxDistance);
            if (away.sqrMagnitude > 0.0001f) away = away.normalized * length;
            offset = Quaternion.Inverse(Quaternion.Euler(0f, frameYaw, 0f)) * away;
            // 따라오기에서는 제한(거리 0.5~2m, 좌우 60도, 위 30도·아래 45도) 밖으로 끌면 경계에서 멈춥니다.
            if (currentFollow) offset = ClampFollow(offset);
            userMoved = true;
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
