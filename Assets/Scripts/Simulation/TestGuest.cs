using System.Collections;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 손님 한 명의 이동 정보, 좌석 정보, 서비스 상태 및 활성 불만을 관리합니다.
    /// 기존 TestGuest 기능에 동시 응대를 위한 손님별 상태가 추가된 전체 코드입니다.
    /// </summary>
    public class TestGuest : MonoBehaviour
    {
        public bool isMoving = false;
        private Animator[] characterAnimators;
        private RuntimeAnimatorController[] movementControllers;
        private RuntimeAnimatorController seatedController;
        private Transform currentSeatTransform;
        private ChairSeatAnchor currentChairAnchor;
        private Transform guestOriginalParent;
        private bool restaurantScaleApplied;
        private bool suppressVerticalRootMotion;
        private float floorHeightY;
        private GuestPlacementSettings placementSettings = GuestPlacementSettings.Default;

        private GuestPlacementSettings Placement =>
            placementSettings ?? GuestPlacementSettings.Default;

        private void Awake()
        {
            guestOriginalParent = transform.parent;
            floorHeightY = transform.position.y;
            characterAnimators = GetComponentsInChildren<Animator>(true);
            movementControllers = new RuntimeAnimatorController[characterAnimators.Length];
            for (int i = 0; i < characterAnimators.Length; i++)
            {
                if (characterAnimators[i] != null)
                {
                    movementControllers[i] = characterAnimators[i].runtimeAnimatorController;
                }
            }
            EnsureCharacterCollider();
        }

        /// <summary>SimulationRunner 인스펙터 튜닝 값을 연결했음.</summary>
        public void ConfigurePlacement(GuestPlacementSettings settings)
        {
            placementSettings = settings ?? GuestPlacementSettings.Default;
        }

        /// <summary>테이블 도착 후 사용할 MoCapCentral 착석 컨트롤러를 연결했음.</summary>
        public void ConfigureSeatedAnimation(RuntimeAnimatorController controller)
        {
            seatedController = controller;
        }

        /// <summary>서로 다른 손님 프리팹의 원본 비율을 유지하면서 식당에 맞게 한 번만 키웠음.</summary>
        public void ApplyRestaurantScale(float scaleMultiplier)
        {
            if (restaurantScaleApplied) return;

            float safeMultiplier = Mathf.Clamp(scaleMultiplier, 0.5f, 1.5f);
            transform.localScale *= safeMultiplier;
            restaurantScaleApplied = true;
        }

        public int guestId;
        public int currentTableId = -1;
        public int seatIndex = -1;
        public float FoodWaitingStartedAt { get; private set; } = -1f;

        public GuestState State { get; private set; } =
            GuestState.Entering;

        public ComplaintInstance ActiveComplaint
        {
            get;
            set;
        }

        public bool HasActiveComplaint =>
            ActiveComplaint != null &&
            !ActiveComplaint.IsFinished;

        /// <summary>
        /// 손님의 현재 서비스 상태를 변경합니다.
        /// 주문, 음식 대기, 식사 등 기존 로직의 완료 지점에서 호출합니다.
        /// </summary>
        public void SetState(GuestState newState)
        {
            State = newState;
        }

        public void BeginWaitingForFood()
        {
            FoodWaitingStartedAt = Time.time;
            SetState(GuestState.WaitingForFood);
        }

        /// <summary>
        /// 손님을 지정된 테이블 좌석으로 이동시킵니다.
        /// 이동이 완료되면 전달받은 콜백을 실행합니다.
        /// </summary>
        public void MoveToTable(
            int tableId,
            int seatIdx,
            Transform tableTransform,
            System.Action onComplete
        )
        {
            currentTableId = tableId;
            seatIndex = seatIdx;
            SetState(GuestState.WaitingForTable);

            if (tableTransform == null)
            {
                Debug.LogError(
                    "테이블 Transform이 없습니다."
                );
                onComplete?.Invoke();
                return;
            }

            Vector3 tableCenter =
                tableTransform.position;

            Vector3 targetPos = tableCenter;

            switch (seatIdx)
            {
                case 0:
                    targetPos +=
                        tableTransform.forward * 1.5f;
                    break;

                case 1:
                    targetPos -=
                        tableTransform.forward * 1.5f;
                    break;

                case 2:
                    targetPos -=
                        tableTransform.right * 1.5f;
                    break;

                case 3:
                    targetPos +=
                        tableTransform.right * 1.5f;
                    break;
            }

            targetPos.y = transform.position.y;

            Vector3[] path = new Vector3[2];

            path[0] = new Vector3(
                targetPos.x,
                transform.position.y,
                transform.position.z
            );

            path[1] = targetPos;

            StartCoroutine(
                MovePathRoutine(
                    path,
                    () =>
                    {
                        Vector3 lookDirection =
                            tableCenter -
                            transform.position;

                        lookDirection.y = 0f;

                        if (
                            lookDirection !=
                            Vector3.zero
                        )
                        {
                            transform.rotation =
                                Quaternion.LookRotation(
                                    lookDirection
                                );
                        }

                        onComplete?.Invoke();
                    }
                )
            );
        }

        public void MoveToSeat(
            int tableId,
            int seatIdx,
            Transform seatTransform,
            System.Action onComplete
        )
        {
            currentTableId = tableId;
            seatIndex = seatIdx;
            SetState(GuestState.WaitingForTable);

            if (seatTransform == null)
            {
                onComplete?.Invoke();
                return;
            }

            currentSeatTransform = seatTransform;
            currentChairAnchor = seatTransform.GetComponent<ChairSeatAnchor>();
            floorHeightY = RestaurantFloorUtility.ResolveFloorHeight(
                transform.position,
                Placement,
                Placement.floorSamplePadding
            );
            SnapFeetToFloor(floorHeightY);

            Vector3 target = seatTransform.position -
                seatTransform.forward * Placement.standDistanceFromSeat;
            float destinationFloorY = RestaurantFloorUtility.ResolveFloorHeight(
                    target,
                    Placement,
                    Placement.floorSamplePadding
                );
            target.y = destinationFloorY;

            Vector3[] path =
            {
                new Vector3(target.x, transform.position.y, transform.position.z),
                target
            };

            StartCoroutine(MovePathRoutine(path, () =>
            {
                transform.rotation = seatTransform.rotation;
                onComplete?.Invoke();
            }));
        }

        /// <summary>
        /// 손님을 착석 위치로 내리고, 완료 후 주문 대기 상태로 변경합니다.
        /// </summary>
        public void Sit(System.Action onComplete)
        {
            StartCoroutine(SitOnChairRoutine(onComplete));
        }

        private IEnumerator SitOnChairRoutine(System.Action onComplete)
        {
            Transform chair = currentChairAnchor != null
                ? currentChairAnchor.chair
                : null;

            if (chair != null)
            {
                Vector3 pulledPosition =
                    currentChairAnchor.chairRestPosition -
                    currentSeatTransform.forward * Placement.chairPullDistance;
                yield return MoveChairRoutine(
                    chair,
                    pulledPosition,
                    Placement.chairPullDuration,
                    true
                );
            }

            PlaySitAnimation();

            float sitDuration = Placement.sitAnimationDuration;
            float startRootY = transform.position.y;
            float targetRootY = ComputeSitRootHeight();
            float elapsed = 0f;
            while (elapsed < sitDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / sitDuration);
                floorHeightY = Mathf.Lerp(startRootY, targetRootY, progress);
                yield return null;
            }

            suppressVerticalRootMotion = false;

            if (chair != null)
            {
                yield return MoveChairRoutine(
                    chair,
                    currentChairAnchor.chairRestPosition,
                    Placement.chairPushDuration,
                    true
                );
            }

            yield return new WaitForSeconds(Placement.postSitAlignDelay);
            AlignToChairSeat();
            SetState(GuestState.WaitingForOrder);
            onComplete?.Invoke();
        }

        /// <summary>착석 후 골반이 좌석 포인트에 오도록 루트 Y를 계산했음.</summary>
        private float ComputeSitRootHeight()
        {
            if (currentSeatTransform == null)
            {
                return floorHeightY;
            }

            Transform hips = GetHumanHipsTransform();
            if (hips != null)
            {
                float hipOffset = hips.position.y - transform.position.y;
                return currentSeatTransform.position.y -
                    hipOffset +
                    Placement.sitHipHeightOffset;
            }

            return RestaurantFloorUtility.ResolveFloorHeight(
                currentSeatTransform.position,
                Placement,
                Placement.floorSamplePadding
            );
        }

        private Transform GetHumanHipsTransform()
        {
            if (characterAnimators == null) return null;

            foreach (Animator animator in characterAnimators)
            {
                if (
                    animator != null &&
                    animator.avatar != null &&
                    animator.avatar.isHuman
                )
                {
                    Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    if (hips != null) return hips;
                }
            }

            return null;
        }

        /// <summary>의자를 빼거나 넣고, 넣을 때는 앉은 손님도 같은 거리만큼 이동했음.</summary>
        private IEnumerator MoveChairRoutine(
            Transform chair,
            Vector3 target,
            float duration,
            bool moveGuestTogether
        )
        {
            Vector3 start = chair.position;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                Vector3 next = Vector3.Lerp(start, target, progress);
                Vector3 delta = next - chair.position;
                chair.position = next;
                if (moveGuestTogether)
                {
                    transform.position += delta;
                }
                yield return null;
            }

            Vector3 finalDelta = target - chair.position;
            chair.position = target;
            if (moveGuestTogether)
            {
                transform.position += finalDelta;
            }
        }

        /// <summary>움직이는 캐릭터에는 변형 MeshCollider 대신 안정적인 캡슐 충돌체를 적용했음.</summary>
        private void EnsureCharacterCollider()
        {
            if (GetComponent<CapsuleCollider>() == null)
            {
                Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
                bool hasBounds = false;
                Bounds bounds = new Bounds(transform.position, Vector3.one);
                foreach (Renderer characterRenderer in renderers)
                {
                    if (characterRenderer == null) continue;
                    if (!hasBounds)
                    {
                        bounds = characterRenderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(characterRenderer.bounds);
                    }
                }

                if (hasBounds)
                {
                    CapsuleCollider capsule = gameObject.AddComponent<CapsuleCollider>();
                    capsule.center = transform.InverseTransformPoint(bounds.center);
                    capsule.height = bounds.size.y;
                    capsule.radius = Mathf.Min(bounds.size.y * 0.22f,
                        Mathf.Max(bounds.size.x, bounds.size.z) * 0.5f);
                }
            }

            Rigidbody body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        /// <summary>착석 동작이 끝나면 캐릭터 루트를 의자 충돌 중심에 맞췄음.</summary>
        private void AlignToChairSeat()
        {
            if (currentSeatTransform == null) return;

            suppressVerticalRootMotion = false;

            Rigidbody body = GetComponent<Rigidbody>();
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.useGravity = false;
            }

            transform.rotation = currentSeatTransform.rotation;

            Transform hips = GetHumanHipsTransform();

            if (hips != null)
            {
                transform.position +=
                    currentSeatTransform.position -
                    hips.position +
                    Vector3.up * Placement.sitHipHeightOffset;
            }
            else
            {
                Vector3 alignedPosition = currentSeatTransform.position;
                alignedPosition.y = transform.position.y;
                transform.position = alignedPosition;
            }

            CapsuleCollider guestCollider = GetComponent<CapsuleCollider>();
            BoxCollider chairCollider =
                currentChairAnchor != null && currentChairAnchor.chair != null
                    ? currentChairAnchor.chair.GetComponent<BoxCollider>()
                    : null;
            if (guestCollider != null && chairCollider != null)
            {
                Physics.IgnoreCollision(guestCollider, chairCollider, true);
            }

            if (currentChairAnchor != null && currentChairAnchor.chair != null)
            {
                transform.SetParent(currentChairAnchor.chair, true);
            }

            if (characterAnimators == null) return;
            foreach (Animator animator in characterAnimators)
            {
                if (animator != null)
                {
                    animator.applyRootMotion = false;
                }
            }
        }

        /// <summary>
        /// 여러 경유점을 순서대로 이동하고 완료 콜백을 실행합니다.
        /// </summary>
        public void LeaveRestaurant(
            Vector3 exitPosition,
            System.Action onComplete
        )
        {
            StopAllCoroutines();
            DetachFromChair();
            SetState(GuestState.Leaving);
            RestoreMovementControllers();

            exitPosition.y = transform.position.y;

            Vector3[] path =
            {
                new Vector3(
                    exitPosition.x,
                    transform.position.y,
                    transform.position.z
                ),
                exitPosition
            };

            StartCoroutine(MovePathRoutine(path, onComplete));
        }

        /// <summary>퇴장할 때 의자 고정을 해제하고 해당 의자와의 충돌을 복원했음.</summary>
        private void DetachFromChair()
        {
            CapsuleCollider guestCollider = GetComponent<CapsuleCollider>();
            BoxCollider chairCollider =
                currentChairAnchor != null && currentChairAnchor.chair != null
                    ? currentChairAnchor.chair.GetComponent<BoxCollider>()
                    : null;

            transform.SetParent(guestOriginalParent, true);
            if (guestCollider != null && chairCollider != null)
            {
                Physics.IgnoreCollision(guestCollider, chairCollider, false);
            }

        }

        /// <summary>
        /// 캐릭터마다 다른 루트 피벗 높이를 렌더러 발끝 기준으로 보정해 처음부터 바닥에 붙였음.
        /// </summary>
        public void SnapFeetToFloor(float floorY)
        {
            floorHeightY = floorY;

            foreach (Animator animator in characterAnimators)
            {
                if (animator != null)
                {
                    animator.Update(0f);
                }
            }

            float footY = GetLowestFootWorldY();
            if (!float.IsNegativeInfinity(footY))
            {
                transform.position += Vector3.up * (floorY - footY);
                floorHeightY = transform.position.y;
                return;
            }

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds combinedBounds = new Bounds();

            foreach (Renderer characterRenderer in renderers)
            {
                if (characterRenderer == null) continue;
                if (!hasBounds)
                {
                    combinedBounds = characterRenderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    combinedBounds.Encapsulate(characterRenderer.bounds);
                }
            }

            if (!hasBounds) return;

            float heightCorrection = floorY - combinedBounds.min.y;
            transform.position += Vector3.up * heightCorrection;
            floorHeightY = transform.position.y;
        }

        private float GetLowestFootWorldY()
        {
            float lowestFootY = float.PositiveInfinity;

            if (characterAnimators == null) return float.NegativeInfinity;

            foreach (Animator animator in characterAnimators)
            {
                if (
                    animator == null ||
                    animator.avatar == null ||
                    !animator.avatar.isHuman
                )
                {
                    continue;
                }

                Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                if (leftFoot != null)
                {
                    lowestFootY = Mathf.Min(lowestFootY, leftFoot.position.y);
                }

                if (rightFoot != null)
                {
                    lowestFootY = Mathf.Min(lowestFootY, rightFoot.position.y);
                }
            }

            return float.IsPositiveInfinity(lowestFootY)
                ? float.NegativeInfinity
                : lowestFootY;
        }

        /// <summary>
        /// 착석 클립 자체의 루트 이동은 적용하지 않았음.
        /// 손님 위치는 빠진 의자와 함께 이동하고 착석 보간 코드가 담당하므로,
        /// 애니메이션의 전후 이동까지 더하면 의자와 어긋나는 문제가 생겼음.
        /// </summary>
        private void OnAnimatorMove()
        {
            if (!suppressVerticalRootMotion || characterAnimators == null)
            {
                return;
            }

            Animator drivingAnimator = null;
            foreach (Animator animator in characterAnimators)
            {
                if (animator != null && animator.enabled && animator.applyRootMotion)
                {
                    drivingAnimator = animator;
                    break;
                }
            }

            if (drivingAnimator == null)
            {
                return;
            }

            // 팔·다리·몸통의 앉는 자세만 사용하고 루트 위치와 방향은 고정했음.
            Vector3 lockedPosition = transform.position;
            lockedPosition.y = floorHeightY;
            transform.position = lockedPosition;
        }

        private void LateUpdate()
        {
            if (!suppressVerticalRootMotion)
            {
                return;
            }

            Vector3 lockedPosition = transform.position;
            if (Mathf.Abs(lockedPosition.y - floorHeightY) > 0.001f)
            {
                lockedPosition.y = floorHeightY;
                transform.position = lockedPosition;
            }
        }

        private IEnumerator MovePathRoutine(
            Vector3[] path,
            System.Action onComplete
        )
        {
            isMoving = true;
            PlayWalkAnimation();

            for (int pathIndex = 0; pathIndex < path.Length; pathIndex++)
            {
                Vector3 target = path[pathIndex];
                float startRootY = transform.position.y;
                float startSurfaceY = RestaurantFloorUtility.ResolveFloorHeight(
                        transform.position,
                        Placement,
                        Placement.floorSamplePadding
                    );
                float rootToFloorOffset = startRootY - startSurfaceY;
                float targetRootY = RestaurantFloorUtility.ResolveFloorHeight(
                        target,
                        Placement,
                        Placement.floorSamplePadding
                    ) + rootToFloorOffset;
                Vector3 segmentStart = transform.position;

                while (HorizontalDistance(transform.position, target) > 0.1f)
                {
                    Vector3 flatDelta = target - transform.position;
                    flatDelta.y = 0f;
                    float segmentLength = new Vector3(
                        target.x - segmentStart.x,
                        0f,
                        target.z - segmentStart.z
                    ).magnitude;
                    float segmentProgress = segmentLength > 0.01f
                        ? 1f - flatDelta.magnitude / segmentLength
                        : 1f;
                    floorHeightY = Mathf.Lerp(startRootY, targetRootY, segmentProgress);

                    Vector3 moveDirection = flatDelta;
                    if (moveDirection.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.Slerp(
                            transform.rotation,
                            Quaternion.LookRotation(moveDirection),
                            12f * Time.deltaTime
                        );
                    }

                    Vector3 nextPosition =
                        Vector3.MoveTowards(
                            transform.position,
                            new Vector3(target.x, transform.position.y, target.z),
                            Placement.walkSpeed * Time.deltaTime
                        );
                    nextPosition.y = floorHeightY;
                    transform.position = nextPosition;

                    yield return null;
                }

                transform.position = new Vector3(target.x, targetRootY, target.z);
                floorHeightY = targetRootY;
            }

            isMoving = false;
            StopCharacterAnimation();
            onComplete?.Invoke();
        }

        private static float HorizontalDistance(Vector3 first, Vector3 second)
        {
            first.y = 0f;
            second.y = 0f;
            return Vector3.Distance(first, second);
        }

        /// <summary>프리팹마다 다른 기본 상태 대신 이동할 때 walk 상태를 강제로 재생했음.</summary>
        private void PlayWalkAnimation()
        {
            if (characterAnimators == null || characterAnimators.Length == 0)
            {
                characterAnimators = GetComponentsInChildren<Animator>(true);
            }

            int walkState = Animator.StringToHash("Base Layer.walk");
            foreach (Animator animator in characterAnimators)
            {
                if (animator == null || animator.runtimeAnimatorController == null) continue;
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.speed = 1f;
                if (animator.HasState(0, walkState))
                {
                    animator.Play(walkState, 0, 0f);
                }
                else
                {
                    animator.Play("walk", 0, 0f);
                }
                animator.Update(0f);
            }
        }

        /// <summary>테이블 또는 좌석에 도착하면 캐릭터 애니메이션을 즉시 멈췄음.</summary>
        private void StopCharacterAnimation()
        {
            if (characterAnimators == null) return;
            foreach (Animator animator in characterAnimators)
            {
                if (animator != null)
                {
                    animator.speed = 0f;
                }
            }
        }

        /// <summary>걷기를 멈추고 MoCapCentral의 의자 착석 전환을 처음부터 재생했음.</summary>
        private void PlaySitAnimation()
        {
            if (seatedController == null || characterAnimators == null) return;

            floorHeightY = transform.position.y;
            suppressVerticalRootMotion = true;

            const string sitStateName =
                "Base Layer.MCU_am_Stand_Trans_SitChairTable_L02a";
            int sitStateHash = Animator.StringToHash(sitStateName);

            foreach (Animator animator in characterAnimators)
            {
                if (animator == null) continue;
                animator.enabled = true;
                animator.applyRootMotion = true;
                animator.runtimeAnimatorController = seatedController;
                animator.Rebind();
                animator.Update(0f);
                animator.speed = 1f;
                if (animator.HasState(0, sitStateHash))
                {
                    animator.Play(sitStateHash, 0, 0f);
                }
                else
                {
                    animator.Play(
                        "MCU_am_Stand_Trans_SitChairTable_L02a",
                        0,
                        0f
                    );
                }
                animator.Update(0f);
            }
        }

        /// <summary>퇴장할 때 캐릭터별 기존 걷기 컨트롤러로 되돌렸음.</summary>
        private void RestoreMovementControllers()
        {
            if (characterAnimators == null || movementControllers == null) return;

            int count = Mathf.Min(characterAnimators.Length, movementControllers.Length);
            for (int i = 0; i < count; i++)
            {
                Animator animator = characterAnimators[i];
                if (animator == null || movementControllers[i] == null) continue;
                animator.runtimeAnimatorController = movementControllers[i];
                animator.applyRootMotion = false;
                animator.speed = 1f;
            }
        }

        /// <summary>
        /// 지정한 시간 이후 완료 콜백을 실행하는 공통 대기 코루틴입니다.
        /// </summary>
        private IEnumerator WaitRoutine(
            float time,
            System.Action onComplete
        )
        {
            yield return new WaitForSeconds(time);
            onComplete?.Invoke();
        }

        /// <summary>
        /// 손님이 제거되기 전에 진행 중인 불만을 실패 처리합니다.
        /// </summary>
        private void OnDestroy()
        {
            if (
                ActiveComplaint != null &&
                !ActiveComplaint.IsFinished
            )
            {
                ActiveComplaint.Fail();
            }
        }
    }
}
