using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Simulation
{
    /// <summary>
    /// 손님 한 명의 이동 정보, 좌석 정보, 서비스 상태 및 활성 불만을 관리합니다.
    /// 기존 TestGuest 기능에 동시 응대를 위한 손님별 상태가 추가된 전체 코드입니다.
    /// </summary>
    public class TestGuest : MonoBehaviour
    {
        public bool isMoving = false;
        public bool isFemale;
        public float footstepStrideLength = 1.4f;
        private Vector3 lastFootstepPosition;
        private Animator[] characterAnimators;
        private RuntimeAnimatorController[] movementControllers;
        private RuntimeAnimatorController seatedController;
        private RuntimeAnimatorController eatingController;
        private GameObject heldSpoon;
        private GameObject heldKnife;

        [Header("식사 도구 손 부착 위치")]
        [SerializeField] private Vector3 spoonHandPosition =
            new Vector3(0.02f, 0.02f, 0.03f);
        [SerializeField] private Vector3 spoonHandRotation =
            new Vector3(0f, 90f, 90f);
        [SerializeField] private Vector3 knifeHandPosition =
            new Vector3(-0.02f, 0.02f, 0.03f);
        [SerializeField] private Vector3 knifeHandRotation =
            new Vector3(0f, -90f, -90f);
        [SerializeField] private float utensilScaleMultiplier = 0.5f;
        private Transform currentSeatTransform;
        private ChairSeatAnchor currentChairAnchor;
        private Transform guestOriginalParent;
        private bool restaurantScaleApplied;
        private bool suppressVerticalRootMotion;
        private float floorHeightY;
        private Vector3 entrancePosition;
        private bool hasEntrancePosition;

        // 바깥 스폰점에서 문을 통해 들어오는 경로(퇴장 시 역순으로 사용)
        private bool hasOutdoorRoute;
        private Vector3 outdoorSpawnPosition;
        private Vector3 doorOutsidePosition;
        private Vector3 doorInsidePosition;

        // 정문을 한 점에 몰리지 않고 지나가도록 팀 순번에 따라 통로를 나눕니다.
        // 입장은 왼쪽(-X), 퇴장은 오른쪽(+X) 절반을 사용합니다.
        private const float DoorLaneInnerOffset = 0.25f;
        private const float DoorLaneOuterOffset = 0.75f;
        private int doorLaneIndex;

        /// <summary>바깥 스폰점에서 대기 위치까지 걸어오는 중이면 true</summary>
        public bool IsArriving { get; private set; }

        /// <summary>정문을 지나 입장하거나 퇴장하는 중인지 여부입니다. 자동문이 사용합니다.</summary>
        public bool IsUsingFrontDoor =>
            (IsArriving && !isWaitingForDoorTurn) ||
            (State == GuestState.Leaving && !leftQueueWithoutEntering);

        // 입장이 정해졌지만 앞 팀원이 들어갈 때까지 줄 자리에서 기다리는 중이면 true
        private bool isWaitingForDoorTurn;
        private bool holdsFrontDoorOpen;

        /// <summary>팀 입장이 시작되어 거리와 상관없이 문을 열어 두어야 하면 true</summary>
        public bool KeepsFrontDoorOpen => IsArriving && holdsFrontDoorOpen;

        /// <summary>대기 줄의 자리로 걸어가는 중이면 true</summary>
        public bool IsWalkingToQueueSlot { get; private set; }

        // 줄 서러 가는 중 다른 손님과 이 시간(초) 이상 맞닿으면 줄에 설 때까지 서로 밀어내지 않습니다.
        private const float CrowdContactLimitSeconds = 1f;
        private bool crowdPassThroughAllowed;
        private bool crowdCollisionOff;
        private float crowdContactTime;

        /// <summary>문 앞 대기 줄에 서 있거나 줄로 걸어가는 중이면 true</summary>
        public bool IsInGuestQueue { get; private set; }

        /// <summary>퇴장 중이고 아직 정문 밖으로 나가지 못했으면 true</summary>
        public bool IsStillInsideWhileLeaving =>
            State == GuestState.Leaving && stillInsideWhileLeaving;

        private bool stillInsideWhileLeaving;
        private bool leftQueueWithoutEntering;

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

        public void ConfigureEatingAnimation(RuntimeAnimatorController controller)
        {
            eatingController = controller;
        }

        public void PlayEatingAnimation()
        {
            if (eatingController == null || characterAnimators == null)
            {
                return;
            }

            foreach (Animator animator in characterAnimators)
            {
                if (animator == null) continue;
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = eatingController;
                animator.Rebind();
                animator.Update(0f);
                animator.speed = 1f;
            }

            AttachEatingUtensils();
        }

        private void AttachEatingUtensils()
        {
            RemoveEatingUtensils();

            Animator humanoidAnimator = null;
            foreach (Animator animator in characterAnimators)
            {
                if (animator != null && animator.isHuman)
                {
                    humanoidAnimator = animator;
                    break;
                }
            }
            if (humanoidAnimator == null) return;

            Transform rightHand = humanoidAnimator.GetBoneTransform(
                HumanBodyBones.RightHand);
            Transform leftHand = humanoidAnimator.GetBoneTransform(
                HumanBodyBones.LeftHand);

            GameObject spoonSource = GameObject.Find("SM_Spoon_URP (2)");
            GameObject knifeSource = GameObject.Find("SM_Knife_URP (3)");

            heldSpoon = CreateHeldUtensil(
                spoonSource, rightHand, "EatingSpoon",
                spoonHandPosition, spoonHandRotation, utensilScaleMultiplier);
            heldKnife = CreateHeldUtensil(
                knifeSource, leftHand, "EatingKnife",
                knifeHandPosition, knifeHandRotation, utensilScaleMultiplier);
        }

        private static GameObject CreateHeldUtensil(
            GameObject source,
            Transform hand,
            string objectName,
            Vector3 localPosition,
            Vector3 localEulerAngles,
            float scaleMultiplier)
        {
            if (source == null || hand == null) return null;

            GameObject utensil = Instantiate(source, hand);
            utensil.name = objectName;
            utensil.transform.localPosition = localPosition;
            utensil.transform.localRotation = Quaternion.Euler(localEulerAngles);
            utensil.transform.localScale = source.transform.localScale * scaleMultiplier;

            foreach (Collider collider in utensil.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (Rigidbody body in utensil.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.useGravity = false;
            }
            return utensil;
        }

        private void RemoveEatingUtensils()
        {
            if (heldSpoon != null) Destroy(heldSpoon);
            if (heldKnife != null) Destroy(heldKnife);
            heldSpoon = null;
            heldKnife = null;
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
        public bool IsSeated { get; private set; }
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
            if (!hasEntrancePosition)
            {
                entrancePosition = transform.position;
                hasEntrancePosition = true;
            }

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
            if (IsSeated)
            {
                onComplete?.Invoke();
                return;
            }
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
            IsSeated = true;
            onComplete?.Invoke();
        }

        /// <summary>
        /// 착석 애니메이션은 골반 자세만 담당하고 캐릭터 루트는 1층 바닥에 유지합니다.
        /// 좌석 높이를 루트 높이로 사용하면 애니메이션 상태가 없는 캐릭터가 테이블 위로 올라갑니다.
        /// </summary>
        private float ComputeSitRootHeight()
        {
            return floorHeightY;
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

            // 캐릭터별 리타게팅/업데이트 속도 차이와 무관하게 전환 클립의
            // 마지막 앉은 자세를 먼저 확정한 뒤 좌석에 정렬합니다.
            FreezeSeatedPose();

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
                Vector3 horizontalCorrection =
                    currentSeatTransform.position - hips.position;
                horizontalCorrection.y = 0f;
                Vector3 alignedPosition = transform.position + horizontalCorrection;
                alignedPosition.y = floorHeightY;
                transform.position = alignedPosition;
            }
            else
            {
                Vector3 alignedPosition = currentSeatTransform.position;
                alignedPosition.y = floorHeightY;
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
            suppressVerticalRootMotion = false;
        }

        private void FreezeSeatedPose()
        {
            if (seatedController == null || characterAnimators == null) return;

            const string sitStateName =
                "Base Layer.MCU_am_Stand_Trans_SitChairTable_L02a";
            int sitStateHash = Animator.StringToHash(sitStateName);

            foreach (Animator animator in characterAnimators)
            {
                if (animator == null || animator.avatar == null ||
                    !animator.avatar.isValid || !animator.avatar.isHuman)
                {
                    continue;
                }

                animator.enabled = true;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.runtimeAnimatorController = seatedController;
                animator.applyRootMotion = false;
                animator.speed = 1f;
                animator.Rebind();
                animator.Update(0f);
                if (animator.HasState(0, sitStateHash))
                {
                    animator.Play(sitStateHash, 0, 0.98f);
                    animator.Update(0f);
                    animator.speed = 0f;
                }
            }
        }

        /// <summary>
        /// 여러 경유점을 순서대로 이동하고 완료 콜백을 실행합니다.
        /// </summary>
        public void LeaveRestaurant(
            Vector3 exitPosition,
            System.Action onComplete,
            System.Action onExitedDoor = null
        )
        {
            StopAllCoroutines();
            RemoveEatingUtensils();
            DetachFromChair();
            IsSeated = false;
            stillInsideWhileLeaving = true;
            SetState(GuestState.Leaving);
            RestoreMovementControllers();

            if (hasEntrancePosition)
            {
                exitPosition = entrancePosition;
            }
            exitPosition.y = transform.position.y;

            // 입장할 때 X축 방향으로 먼저 이동한 뒤 Z축으로 좌석에
            // 접근했으므로, 퇴장은 그 경로를 역순(Z → X)으로 되돌아갑니다.
            Vector3 firstPoint = new Vector3(
                transform.position.x,
                transform.position.y,
                exitPosition.z
            );

            if (hasOutdoorRoute)
            {
                // 바깥에서 들어온 손님은 대기 위치 → 문 안쪽 → 문 바깥 → 처음 스폰점으로 나갑니다.
                // 문 바깥까지 나간 시점을 대기 줄 입장 조건으로 사용합니다.
                Vector3[] insidePath =
                {
                    firstPoint,
                    exitPosition,
                    GetDoorLanePoint(doorInsidePosition, false),
                    GetDoorLanePoint(doorOutsidePosition, false)
                };
                Vector3[] outsidePath = { outdoorSpawnPosition };

                StartCoroutine(MovePathRoutine(insidePath, () =>
                {
                    stillInsideWhileLeaving = false;
                    onExitedDoor?.Invoke();
                    StartCoroutine(MovePathRoutine(outsidePath, onComplete));
                }));
                return;
            }

            Vector3[] path = { firstPoint, exitPosition };
            StartCoroutine(MovePathRoutine(path, () =>
            {
                onExitedDoor?.Invoke();
                onComplete?.Invoke();
            }));
        }

        /// <summary>
        /// 바깥 스폰점에서 문(바깥 → 안쪽)을 지나 대기 위치까지 걸어오게 합니다.
        /// 퇴장할 때는 같은 경로를 거꾸로 걸어 처음 스폰점으로 나갑니다.
        /// </summary>
        public void ArriveFromOutdoor(
            Vector3 spawnPosition,
            Vector3 doorOutside,
            Vector3 doorInside,
            Vector3 arrivalPosition,
            System.Action onComplete = null,
            int teamMemberIndex = 0,
            float startDelay = 0f)
        {
            hasOutdoorRoute = true;
            outdoorSpawnPosition = spawnPosition;
            doorOutsidePosition = doorOutside;
            doorInsidePosition = doorInside;
            doorLaneIndex = teamMemberIndex;
            IsArriving = true;

            StartCoroutine(EnterThroughDoorRoutine(startDelay, arrivalPosition, onComplete));
        }

        private Vector3 GetDoorLanePoint(Vector3 doorPoint, bool entering)
        {
            float offset = doorLaneIndex % 2 == 0 ? DoorLaneInnerOffset : DoorLaneOuterOffset;
            return doorPoint + Vector3.right * (entering ? -offset : offset);
        }

        private IEnumerator EnterThroughDoorRoutine(
            float startDelay,
            Vector3 arrivalPosition,
            System.Action onComplete)
        {
            if (startDelay > 0f)
            {
                yield return new WaitForSeconds(startDelay);
            }

            Vector3 laneOutside = GetDoorLanePoint(doorOutsidePosition, true);
            Vector3 laneInside = GetDoorLanePoint(doorInsidePosition, true);
            Vector3[] path = { laneOutside, laneInside, arrivalPosition };

            yield return MovePathRoutine(path, null);
            IsArriving = false;
            onComplete?.Invoke();
        }

        /// <summary>도착이 너무 오래 걸리면 대기 위치로 바로 옮겨 입장 흐름이 멈추지 않게 합니다.</summary>
        public void FinishArrivalImmediately(Vector3 arrivalPosition)
        {
            if (!IsArriving) return;

            StopAllCoroutines();
            isMoving = false;
            StopCharacterAnimation();
            transform.position = arrivalPosition;
            floorHeightY = arrivalPosition.y;
            isWaitingForDoorTurn = false;
            IsArriving = false;
        }

        /// <summary>문으로 바로 걷지 않고 대기 줄로 갈 손님의 입장·퇴장 경로를 기억합니다.</summary>
        public void PrepareOutdoorRoute(
            Vector3 spawnPosition,
            Vector3 doorOutside,
            Vector3 doorInside,
            int teamMemberIndex)
        {
            hasOutdoorRoute = true;
            outdoorSpawnPosition = spawnPosition;
            doorOutsidePosition = doorOutside;
            doorInsidePosition = doorInside;
            doorLaneIndex = teamMemberIndex;
            IsInGuestQueue = true;
        }

        /// <summary>대기 줄의 자리로 걸어갑니다. 줄에 서 있는 동안 자동문은 열리지 않습니다.</summary>
        public void WalkToQueueSlot(
            Vector3 slotPosition,
            Vector3? lanePoint,
            Vector3 faceDirection,
            System.Action onArrived,
            float startDelay = 0f)
        {
            StopAllCoroutines();
            IsWalkingToQueueSlot = true;
            ResetCrowdPassThrough(true);

            Vector3[] path = lanePoint.HasValue
                ? new[] { lanePoint.Value, slotPosition }
                : new[] { slotPosition };

            StartCoroutine(WalkToQueueSlotRoutine(path, startDelay, faceDirection, onArrived));
        }

        private IEnumerator WalkToQueueSlotRoutine(
            Vector3[] path,
            float startDelay,
            Vector3 faceDirection,
            System.Action onArrived)
        {
            if (startDelay > 0f)
            {
                yield return new WaitForSeconds(startDelay);
            }

            yield return MovePathRoutine(path, null);

            IsWalkingToQueueSlot = false;
            ResetCrowdPassThrough(false);

            faceDirection.y = 0f;
            if (faceDirection.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(faceDirection);
            }

            onArrived?.Invoke();
        }

        private void ResetCrowdPassThrough(bool allowed)
        {
            crowdPassThroughAllowed = allowed;
            crowdCollisionOff = false;
            crowdContactTime = 0f;
        }

        /// <summary>대기 줄에서 호출되어 정문을 지난 뒤 자기 테이블 자리로 곧장 가서 앉습니다.</summary>
        public void EnterFromQueueToSeat(
            Vector3 lanePoint,
            int tableId,
            int seatIdx,
            Transform seatTransform,
            System.Action onSeated)
        {
            StopAllCoroutines();
            isMoving = false;
            StopCharacterAnimation();
            IsInGuestQueue = false;
            IsWalkingToQueueSlot = false;
            ResetCrowdPassThrough(false);
            isWaitingForDoorTurn = false;
            IsArriving = true;

            StartCoroutine(EnterDoorThenSeatRoutine(lanePoint, tableId, seatIdx, seatTransform, onSeated));
        }

        private IEnumerator EnterDoorThenSeatRoutine(
            Vector3 lanePoint,
            int tableId,
            int seatIdx,
            Transform seatTransform,
            System.Action onSeated)
        {
            Vector3[] toDoor =
            {
                lanePoint,
                GetDoorLanePoint(doorOutsidePosition, true),
                GetDoorLanePoint(doorInsidePosition, true)
            };

            yield return MovePathRoutine(toDoor, null);

            IsArriving = false;
            MoveToSeat(tableId, seatIdx, seatTransform, () => Sit(onSeated));
        }

        /// <summary>팀 입장이 시작되면 마지막 손님이 들어갈 때까지 문을 열어 둡니다.</summary>
        public void HoldFrontDoorOpenForTeam()
        {
            isWaitingForDoorTurn = false;
            holdsFrontDoorOpen = true;
        }

        /// <summary>입장이 정해진 팀원이 자기 차례까지 줄 자리에서 기다리게 합니다. 자동문은 열리지 않습니다.</summary>
        public void MarkWaitingForDoorTurn()
        {
            IsInGuestQueue = false;
            isWaitingForDoorTurn = true;
            IsArriving = true;
        }

        /// <summary>대기를 포기하고 문을 지나지 않은 채 처음 스폰점으로 돌아갑니다.</summary>
        public void LeaveQueue(Vector3 lanePoint, System.Action onComplete)
        {
            StopAllCoroutines();
            IsInGuestQueue = false;
            IsWalkingToQueueSlot = false;
            ResetCrowdPassThrough(false);
            leftQueueWithoutEntering = true;
            stillInsideWhileLeaving = false;
            SetState(GuestState.Leaving);

            Vector3[] path = { lanePoint, outdoorSpawnPosition };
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

        private const float StuckWalkSeconds = 3f;
        private const float MinimumWalkProgress = 0.02f;

        private IEnumerator MovePathRoutine(
            Vector3[] path,
            System.Action onComplete
        )
        {
            isMoving = true;
            PlayWalkAnimation();
            lastFootstepPosition = transform.position;

            path = ResolveNavigationPath(path);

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
                // 1층 이동 중 잘못 검출된 상층 메시로 순간 상승하는 것을 마지막으로 차단합니다.
                targetRootY = Mathf.Clamp(
                    targetRootY,
                    startRootY - 0.25f,
                    startRootY + 0.25f);
                Vector3 segmentStart = transform.position;
                float closestDistance = HorizontalDistance(transform.position, target);
                float lastProgressTime = Time.time;

                while (HorizontalDistance(transform.position, target) > 0.1f)
                {
                    // 다른 손님이나 의자에 막혀 더 가까워지지 못하면 목적지로 옮겨 입장 흐름이 멈추지 않게 합니다.
                    float currentDistance = HorizontalDistance(transform.position, target);
                    if (currentDistance < closestDistance - MinimumWalkProgress)
                    {
                        closestDistance = currentDistance;
                        lastProgressTime = Time.time;
                    }
                    else if (Time.time - lastProgressTime > StuckWalkSeconds)
                    {
                        break;
                    }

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

                    Vector3 moveDirection = GetObstacleAvoidanceDirection(
                        flatDelta.normalized);
                    moveDirection = GetCrowdSeparatedDirection(moveDirection);
                    if (moveDirection.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.Slerp(
                            transform.rotation,
                            Quaternion.LookRotation(moveDirection),
                            12f * Time.deltaTime
                        );
                    }

                    Vector3 nextPosition =
                        transform.position +
                        moveDirection.normalized *
                        Mathf.Min(
                            flatDelta.magnitude,
                            Placement.walkSpeed * Time.deltaTime);
                    if (nextPosition.x != nextPosition.x ||
                        nextPosition.z != nextPosition.z)
                    {
                        nextPosition = transform.position;
                    }
                    nextPosition.y = floorHeightY;
                    transform.position = nextPosition;

                    if (Vector3.Distance(transform.position, lastFootstepPosition) >=
                        footstepStrideLength)
                    {
                        AudioManager.Instance.PlayFootstep(isFemale, transform.position);
                        lastFootstepPosition = transform.position;
                    }

                    yield return null;
                }

                transform.position = new Vector3(target.x, targetRootY, target.z);
                floorHeightY = targetRootY;
            }

            isMoving = false;
            StopCharacterAnimation();
            onComplete?.Invoke();
        }

        /// <summary>
        /// 베이크된 NavMesh가 있으면 코너 경로를 사용하고, 없으면 기존 목적지에
        /// 로컬 Collider 회피를 적용합니다.
        /// </summary>
        private Vector3[] ResolveNavigationPath(Vector3[] requestedPath)
        {
            if (requestedPath == null || requestedPath.Length == 0)
            {
                return requestedPath;
            }

            List<Vector3> resolved = new List<Vector3>();
            Vector3 current = transform.position;

            foreach (Vector3 destination in requestedPath)
            {
                if (NavMesh.SamplePosition(current, out NavMeshHit startHit, 2f,
                        NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(destination, out NavMeshHit endHit, 2f,
                        NavMesh.AllAreas))
                {
                    NavMeshPath navPath = new NavMeshPath();
                    if (NavMesh.CalculatePath(startHit.position, endHit.position,
                            NavMesh.AllAreas, navPath) &&
                        navPath.status == NavMeshPathStatus.PathComplete &&
                        navPath.corners.Length > 1)
                    {
                        for (int i = 1; i < navPath.corners.Length; i++)
                        {
                            resolved.Add(navPath.corners[i]);
                        }
                        current = destination;
                        continue;
                    }
                }

                resolved.Add(destination);
                current = destination;
            }

            return resolved.ToArray();
        }

        private Vector3 GetObstacleAvoidanceDirection(Vector3 desiredDirection)
        {
            if (desiredDirection.sqrMagnitude < 0.001f)
            {
                return Vector3.zero;
            }

            Vector3 origin = transform.position + Vector3.up * 0.65f;
            RaycastHit[] hits = Physics.SphereCastAll(
                origin,
                0.28f,
                desiredDirection,
                0.9f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            RaycastHit closest = default;
            bool blocked = false;
            float closestDistance = float.PositiveInfinity;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null ||
                    hit.collider.transform == transform ||
                    hit.collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                // 손님이 우선입니다. 플레이어는 피하지 않고 PlayerLocomotion이 밀어냅니다.
                if (hit.collider is CharacterController)
                {
                    continue;
                }

                // 손님끼리는 아래의 군중 분리 로직이 담당합니다. 먼저 앉은 손님을
                // 고정 장애물로 취급하면 뒤 손님이 좌석 앞에서 무한 회피합니다.
                TestGuest hitGuest = hit.collider.GetComponentInParent<TestGuest>();
                if (hitGuest != null)
                {
                    continue;
                }

                if (hit.distance < closestDistance)
                {
                    closest = hit;
                    closestDistance = hit.distance;
                    blocked = true;
                }
            }

            if (!blocked)
            {
                return desiredDirection;
            }

            Vector3 slide = Vector3.ProjectOnPlane(
                desiredDirection,
                closest.normal);
            slide.y = 0f;
            if (slide.sqrMagnitude < 0.05f)
            {
                slide = Vector3.Cross(Vector3.up, desiredDirection);
                Vector3 obstacleOffset = closest.point - transform.position;
                if (Vector3.Dot(slide, obstacleOffset) > 0f)
                {
                    slide = -slide;
                }
            }

            return (desiredDirection * 0.25f + slide.normalized * 0.75f)
                .normalized;
        }

        /// <summary>NavMesh 경로를 유지하면서 이동 중인 손님끼리 겹치지 않게 분리합니다.</summary>
        private Vector3 GetCrowdSeparatedDirection(Vector3 desiredDirection)
        {
            float radius = Placement.guestSeparationRadius;
            if (radius <= 0.01f || crowdCollisionOff) return desiredDirection;

            Collider[] nearby = Physics.OverlapSphere(
                transform.position + Vector3.up * 0.65f,
                radius,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            Vector3 separation = Vector3.zero;

            foreach (Collider nearbyCollider in nearby)
            {
                if (nearbyCollider == null ||
                    nearbyCollider.transform == transform ||
                    nearbyCollider.transform.IsChildOf(transform))
                {
                    continue;
                }

                TestGuest other = nearbyCollider.GetComponentInParent<TestGuest>();
                if (other == null || other == this || !other.isMoving)
                {
                    continue;
                }

                Vector3 away = transform.position - other.transform.position;
                away.y = 0f;
                float distance = away.magnitude;
                if (distance < 0.001f)
                {
                    away = transform.right;
                    distance = 0.001f;
                }

                float weight = 1f - Mathf.Clamp01(distance / radius);
                separation += away.normalized * weight;
            }

            if (separation.sqrMagnitude < 0.001f)
            {
                crowdContactTime = 0f;
                return desiredDirection;
            }

            if (crowdPassThroughAllowed)
            {
                crowdContactTime += Time.deltaTime;
                if (crowdContactTime >= CrowdContactLimitSeconds)
                {
                    crowdCollisionOff = true;
                    return desiredDirection;
                }
            }

            return (desiredDirection +
                    separation.normalized * Placement.guestSeparationStrength)
                .normalized;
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
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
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
            RemoveEatingUtensils();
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
