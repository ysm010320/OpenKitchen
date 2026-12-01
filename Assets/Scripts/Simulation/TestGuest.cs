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
        private float lastWalkPhase;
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
            PlayEatingAnimation(EatingStyleSet.Style.KnifeFork, null);
        }

        /// <summary>
        /// 메뉴에 맞는 방식으로 먹습니다(2026-11-29). style 의 애니메이터가 styleSet 에 있으면 그것을,
        /// 없으면 기본(포크·나이프) 애니메이터를 씁니다. 손에 쥐는 도구도 방식에 맞게 바꿉니다.
        /// </summary>
        public void PlayEatingAnimation(EatingStyleSet.Style style, EatingStyleSet styleSet)
        {
            RuntimeAnimatorController controller = styleSet != null ? styleSet.GetController(style) : null;
            if (controller == null)
            {
                controller = eatingController;
                style = EatingStyleSet.Style.KnifeFork;
            }

            if (controller == null || characterAnimators == null)
            {
                return;
            }

            foreach (Animator animator in characterAnimators)
            {
                if (animator == null) continue;
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = controller;
                animator.Rebind();
                animator.Update(0f);
                animator.speed = 1f;
            }

            AttachEatingUtensils(style, styleSet);
        }

        private void AttachEatingUtensils(EatingStyleSet.Style style, EatingStyleSet styleSet)
        {
            RemoveEatingUtensils();
            if (style == EatingStyleSet.Style.Hands) return; // 손으로 들고 먹음

            Animator humanoid = null;
            foreach (Animator animator in characterAnimators)
            {
                if (animator != null && animator.isHuman)
                {
                    humanoid = animator;
                    break;
                }
            }
            if (humanoid == null) return;

            if (style == EatingStyleSet.Style.KnifeFork)
            {
                AttachEatingUtensils();
                return;
            }

            Transform rightHand = humanoid.GetBoneTransform(HumanBodyBones.RightHand);
            GameObject spoonSource = GameObject.Find("SM_Spoon_URP (2)");

            if (style == EatingStyleSet.Style.Spoon)
            {
                // 오른손에 숟가락 하나만 쥡니다(기존 숟가락 위치·각도 그대로).
                heldSpoon = CreateHeldUtensil(
                    spoonSource, rightHand, "EatingSpoon",
                    spoonHandPosition, spoonHandRotation, utensilScaleMultiplier);
                return;
            }

            // 젓가락: 숟가락을 쥐는 자리·방향에 젓가락 두 짝을 나란히 쥡니다.
            if (styleSet == null || styleSet.chopstickPrefab == null || rightHand == null) return;

            GameObject pose = new GameObject("EatingChopsticks");
            pose.transform.SetParent(rightHand, false);
            pose.transform.localPosition = spoonHandPosition;
            pose.transform.localRotation = Quaternion.Euler(spoonHandRotation) * GetSpoonLongAxisRotation(spoonSource);
            heldSpoon = pose;

            float meshLength = 0.25f;
            MeshFilter chopstickMesh = styleSet.chopstickPrefab.GetComponentInChildren<MeshFilter>();
            if (chopstickMesh != null && chopstickMesh.sharedMesh != null)
            {
                meshLength = Mathf.Max(0.01f, chopstickMesh.sharedMesh.bounds.size.z);
            }
            float handScale = Mathf.Max(0.0001f, Mathf.Abs(rightHand.lossyScale.x));
            float scale = styleSet.chopstickWorldLength / meshLength / handScale;

            for (int i = 0; i < 2; i++)
            {
                GameObject stick = Instantiate(styleSet.chopstickPrefab, pose.transform);
                stick.name = "Chopstick" + i;
                // 두 짝을 1.2cm 벌리고 끝이 살짝 모이게 합니다.
                stick.transform.localPosition = new Vector3(i == 0 ? -0.006f : 0.006f, 0f, 0f) / handScale;
                stick.transform.localRotation = Quaternion.Euler(0f, i == 0 ? 2f : -2f, 0f);
                stick.transform.localScale = Vector3.one * scale;
                foreach (Collider stickCollider in stick.GetComponentsInChildren<Collider>(true)) stickCollider.enabled = false;
            }
        }

        /// <summary>
        /// 숟가락 모델이 어느 축으로 길게 놓였는지 보고, 젓가락(+Z 로 긴 모델)을 그 축에 맞추는 회전입니다.
        /// </summary>
        private static Quaternion GetSpoonLongAxisRotation(GameObject spoonSource)
        {
            MeshFilter spoonMesh = spoonSource != null ? spoonSource.GetComponentInChildren<MeshFilter>() : null;
            if (spoonMesh == null || spoonMesh.sharedMesh == null) return Quaternion.identity;

            Vector3 size = spoonMesh.sharedMesh.bounds.size;
            if (size.x >= size.y && size.x >= size.z) return Quaternion.Euler(0f, 90f, 0f);
            if (size.y >= size.x && size.y >= size.z) return Quaternion.Euler(-90f, 0f, 0f);
            return Quaternion.identity;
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

            Vector3 target = GetSitStartPosition(seatTransform);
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

            System.Action arrived = () =>
            {
                transform.rotation = seatTransform.rotation;
                onComplete?.Invoke();
            };

            // 길찾기는 NavMesh 위 가장 가까운 점까지만 가므로, 앉기 시작 자리가 NavMesh 밖(의자 옆)이면
            // 마지막 몇 걸음은 곧장 걸어 정확히 그 자리에 섭니다. 앉는 순간 골반이 의자 위에 오게 하려는 것입니다.
            StartCoroutine(MovePathRoutine(path, () =>
            {
                if (HorizontalDistance(transform.position, target) > 0.05f)
                {
                    StartCoroutine(MovePathRoutine(new[] { target }, arrived, null, 1));
                    return;
                }
                arrived();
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

        /// <summary>
        /// 앉기 동작을 시작할 자리입니다. 앉는 순간 골반이 뺀 의자의 자리 위에 오도록 섭니다
        /// (예전: 자리 뒤 standDistanceFromSeat, 그 뒤 끝 자세로 건너뛰며 자리에 맞춤).
        /// </summary>
        private Vector3 GetSitStartPosition(Transform seat)
        {
            float scale = Mathf.Max(transform.lossyScale.y, 0.01f);
            Vector3 pulledSeat = seat.position - seat.forward * Placement.chairPullDistance;
            return pulledSeat -
                seat.right * (GuestAnimationTuning.SitClipHipsSide * scale) -
                seat.forward * (GuestAnimationTuning.SitClipHipsForward * scale);
        }

        private IEnumerator SitOnChairRoutine(System.Action onComplete)
        {
            Transform chair = currentChairAnchor != null
                ? currentChairAnchor.chair
                : null;
            float scale = Mathf.Max(transform.lossyScale.y, 0.01f);

            // 동작을 처음부터 끝까지 틀고, 의자는 손이 당길 때·당겨 앉을 때 함께 움직입니다(2026-11-27).
            // 예전에는 동작 전에 의자를 0.3초 만에 빼고, 동작 0.9초 뒤 의자를 넣은 다음 앉은 끝 자세로 건너뛰어서
            // 손과 의자가 따로 움직였습니다.
            PlaySitAnimation();

            yield return new WaitForSeconds(GuestAnimationTuning.SitClipPullStart);
            if (chair != null)
            {
                Vector3 pulledPosition =
                    currentChairAnchor.chairRestPosition -
                    currentSeatTransform.forward * Placement.chairPullDistance;
                yield return MoveChairRoutine(chair, pulledPosition, GuestAnimationTuning.SitClipPullEnd - GuestAnimationTuning.SitClipPullStart, 0f);
            }
            else
            {
                yield return new WaitForSeconds(GuestAnimationTuning.SitClipPullEnd - GuestAnimationTuning.SitClipPullStart);
            }

            yield return new WaitForSeconds(GuestAnimationTuning.SitClipScootStart - GuestAnimationTuning.SitClipPullEnd);
            if (chair != null)
            {
                // 동작도 골반을 앞으로 옮기므로, 손님 루트는 의자가 가는 거리에서 그만큼 뺀 만큼만 같이 옮깁니다.
                float guestShare = Mathf.Clamp01(
                    (Placement.chairPullDistance - GuestAnimationTuning.SitClipScootForward * scale) /
                    Mathf.Max(Placement.chairPullDistance, 0.01f));
                yield return MoveChairRoutine(
                    chair,
                    currentChairAnchor.chairRestPosition,
                    GuestAnimationTuning.SitClipScootEnd - GuestAnimationTuning.SitClipScootStart,
                    guestShare);
            }
            else
            {
                yield return new WaitForSeconds(GuestAnimationTuning.SitClipScootEnd - GuestAnimationTuning.SitClipScootStart);
            }

            yield return new WaitForSeconds(GuestAnimationTuning.SitClipSettled - GuestAnimationTuning.SitClipScootEnd);
            yield return new WaitForSeconds(Placement.postSitAlignDelay);
            AlignToChairSeat();
            SetState(GuestState.WaitingForOrder);
            IsSeated = true;
            onComplete?.Invoke();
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

        /// <summary>
        /// 의자를 빼거나 넣습니다. guestShare 는 의자가 움직인 거리 중 손님도 같이 옮길 비율입니다
        /// (0: 의자만, 1: 앉은 손님도 같은 거리).
        /// </summary>
        private IEnumerator MoveChairRoutine(
            Transform chair,
            Vector3 target,
            float duration,
            float guestShare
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
                transform.position += delta * guestShare;
                yield return null;
            }

            Vector3 finalDelta = target - chair.position;
            chair.position = target;
            transform.position += finalDelta * guestShare;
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

            // 일어나면 먼저 의자 밖으로 곧장 빠져나옵니다(2026-11-27). 앉은 자리는 NavMesh 밖이라,
            // 바로 길찾기를 하면 자기 의자·테이블을 가로질러 걸었습니다.
            Vector3 standPoint = GetStandUpExitPoint();

            // 입장할 때 X축 방향으로 먼저 이동한 뒤 Z축으로 좌석에
            // 접근했으므로, 퇴장은 그 경로를 역순(Z → X)으로 되돌아갑니다.
            Vector3 firstPoint = new Vector3(
                standPoint.x,
                transform.position.y,
                exitPosition.z
            );

            if (hasOutdoorRoute)
            {
                // 바깥에서 들어온 손님은 대기 위치 → 문 안쪽 → 문 바깥 → 처음 스폰점으로 나갑니다.
                // 문 바깥까지 나간 시점을 대기 줄 입장 조건으로 사용합니다.
                Vector3[] insidePath =
                {
                    standPoint,
                    firstPoint,
                    exitPosition,
                    GetDoorLanePoint(doorInsidePosition, false),
                    GetDoorLanePoint(doorOutsidePosition, false)
                };
                Vector3[] outsidePath = { outdoorSpawnPosition };

                // 문 안쪽 지점(3번)까지는 가게 안 속도, 문 바깥으로 나가는 구간(4번)부터는 밖 속도입니다.
                StartCoroutine(StandUpThenWalkRoutine(MovePathRoutine(insidePath, () =>
                {
                    stillInsideWhileLeaving = false;
                    onExitedDoor?.Invoke();
                    StartCoroutine(MovePathRoutine(outsidePath, onComplete, AllOutdoorLegs));
                }, leg => leg >= 4, 1)));
                return;
            }

            Vector3[] path = { standPoint, firstPoint, exitPosition };
            StartCoroutine(StandUpThenWalkRoutine(MovePathRoutine(path, () =>
            {
                onExitedDoor?.Invoke();
                onComplete?.Invoke();
            }, null, 1)));
        }

        /// <summary>
        /// 식사를 마치고 일어나 계산대(단상) 앞까지 걸어갑니다(2026-11-28, 응대 체험).
        /// 상태는 Leaving 이지만 아직 가게 안에서 나가는 중은 아니라서 다음 팀 입장을 막지 않습니다.
        /// 도착하면 faceDirection 쪽을 보고 onArrived 를 부릅니다. 그 뒤 LeaveRestaurant 로 나갑니다.
        /// </summary>
        public void WalkToCheckout(Vector3 checkoutPosition, Vector3 faceDirection, System.Action onArrived)
        {
            StopAllCoroutines();
            RemoveEatingUtensils();
            DetachFromChair();
            IsSeated = false;
            stillInsideWhileLeaving = false;
            SetState(GuestState.Leaving);
            RestoreMovementControllers();

            checkoutPosition.y = transform.position.y;
            Vector3 standPoint = GetStandUpExitPoint();
            Vector3[] path = { standPoint, checkoutPosition };

            StartCoroutine(StandUpThenWalkRoutine(MovePathRoutine(path, () =>
            {
                // 계산대에서 다시 나갈 때 자기 의자 쪽으로 되돌아가지 않도록 좌석 기억을 지웁니다.
                currentSeatTransform = null;
                currentChairAnchor = null;

                faceDirection.y = 0f;
                if (faceDirection.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(faceDirection);
                }
                // 걷기 동작을 멈춘 채 굳히면 걷다 만 자세가 되므로, 서 있는(idle) 동작으로 바꿉니다.
                PlayIdleAnimation();
                onArrived?.Invoke();
            }, null, 1)));
        }

        /// <summary>
        /// 일어날 때 앉을 때를 거꾸로 합니다(2026-11-27): 의자를 손님과 함께 뒤로 빼고, 손님이 걸어 나간 뒤
        /// 의자를 제자리로 밀어 넣습니다. 예전에는 의자를 넣어 둔 채로 일어나 자기 의자를 뚫고 물러났습니다.
        /// </summary>
        private IEnumerator StandUpThenWalkRoutine(IEnumerator walk)
        {
            Transform chair = currentChairAnchor != null ? currentChairAnchor.chair : null;
            if (chair != null && currentSeatTransform != null)
            {
                Vector3 pulledPosition =
                    currentChairAnchor.chairRestPosition -
                    currentSeatTransform.forward * Placement.chairPullDistance;
                yield return MoveChairRoutine(chair, pulledPosition, Placement.chairPullDuration, 1f);
                StartCoroutine(PushChairBackRoutine(chair, currentChairAnchor.chairRestPosition));
            }

            yield return walk;
        }

        /// <summary>
        /// 일어나서 처음 걸어갈 곳입니다. 의자를 손님과 함께 뺀 뒤에는 의자가 손님 바로 뒤에 있으므로,
        /// 뒤가 아니라 옆(통로 쪽)으로 한 걸음 빠집니다. 양옆 중 NavMesh 위이고 다른 의자(빠진 자리 포함)와
        /// 겹치지 않는 쪽, 둘 다 되면 나가는 문에 가까운 쪽을 고릅니다. 둘 다 안 되면 예전처럼 의자 뒤로 물러납니다.
        /// </summary>
        private Vector3 GetStandUpExitPoint()
        {
            if (currentSeatTransform == null) return transform.position;

            Vector3 behind = currentSeatTransform.position -
                currentSeatTransform.forward * Placement.standDistanceFromSeat;
            behind.y = transform.position.y;

            Transform chair = currentChairAnchor != null ? currentChairAnchor.chair : null;
            if (chair == null) return behind;

            Vector3 afterPull = transform.position - currentSeatTransform.forward * Placement.chairPullDistance;
            Vector3 exitTarget = hasOutdoorRoute ? doorInsidePosition : entrancePosition;
            Vector3 best = behind;
            float bestDistance = float.PositiveInfinity;
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 candidate = afterPull + currentSeatTransform.right * (side * GuestAnimationTuning.StandUpSideStep);
                candidate.y = transform.position.y;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit _, 0.2f, NavMesh.AllAreas)) continue;
                if (IsNearOtherChair(candidate)) continue;

                float distance = HorizontalDistance(candidate, exitTarget);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>다른 의자의 제자리나 빠진 자리(같은 팀이 함께 일어날 때)와 가까우면 true 입니다.</summary>
        private bool IsNearOtherChair(Vector3 point)
        {
            foreach (ChairSeatAnchor anchor in FindObjectsByType<ChairSeatAnchor>(FindObjectsSortMode.None))
            {
                if (anchor == null || anchor == currentChairAnchor || anchor.chair == null) continue;

                Vector3 rest = anchor.chairRestPosition;
                Vector3 pulled = rest - anchor.transform.forward * Placement.chairPullDistance;
                if (HorizontalDistance(point, rest) < GuestAnimationTuning.StandUpChairClearance ||
                    HorizontalDistance(point, pulled) < GuestAnimationTuning.StandUpChairClearance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>손님이 의자에서 조금 떨어진 뒤 의자를 제자리로 밀어 넣습니다.</summary>
        private IEnumerator PushChairBackRoutine(Transform chair, Vector3 restPosition)
        {
            yield return new WaitForSeconds(GuestAnimationTuning.ChairPushBackDelay);
            yield return MoveChairRoutine(chair, restPosition, Placement.chairPushDuration, 0f);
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

            // 문 안쪽 지점(1번)에 닿을 때까지는 밖 속도, 그 뒤 대기 위치까지는 가게 안 속도입니다.
            yield return MovePathRoutine(path, null, leg => leg < 2);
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

            yield return MovePathRoutine(path, null, AllOutdoorLegs);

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
        /// <summary>
        /// 응대 체험: 문을 지나 가게 안 대기 자리에 서서 직원 안내(맞이하기)를 기다리는 중이면 true 입니다.
        /// </summary>
        public bool IsWaitingForGuide { get; private set; }

        public void EnterFromQueueToSeat(
            Vector3 lanePoint,
            int tableId,
            int seatIdx,
            Transform seatTransform,
            System.Action onSeated,
            Vector3? insideWaitPosition = null,
            System.Func<bool> canGoToSeat = null,
            System.Func<(int tableId, Transform seat)> resolveSeat = null)
        {
            StopAllCoroutines();
            isMoving = false;
            StopCharacterAnimation();
            IsInGuestQueue = false;
            IsWalkingToQueueSlot = false;
            ResetCrowdPassThrough(false);
            isWaitingForDoorTurn = false;
            IsArriving = true;
            IsWaitingForGuide = false;

            StartCoroutine(EnterDoorThenSeatRoutine(lanePoint, tableId, seatIdx, seatTransform, onSeated,
                insideWaitPosition, canGoToSeat, resolveSeat));
        }

        private IEnumerator EnterDoorThenSeatRoutine(
            Vector3 lanePoint,
            int tableId,
            int seatIdx,
            Transform seatTransform,
            System.Action onSeated,
            Vector3? insideWaitPosition,
            System.Func<bool> canGoToSeat,
            System.Func<(int tableId, Transform seat)> resolveSeat)
        {
            Vector3[] toDoor =
            {
                lanePoint,
                GetDoorLanePoint(doorOutsidePosition, true),
                GetDoorLanePoint(doorInsidePosition, true)
            };

            // 줄에서 문 안쪽 지점까지는 밖 속도입니다. 그 뒤 자리까지(MoveToSeat)는 가게 안 속도입니다.
            yield return MovePathRoutine(toDoor, null, AllOutdoorLegs);

            IsArriving = false;

            // 응대 체험: 가게 안 대기 자리에서 직원이 맞이하고 안내할 때까지 서서 기다립니다.
            if (insideWaitPosition.HasValue && canGoToSeat != null)
            {
                Vector3 waitPosition = insideWaitPosition.Value;
                waitPosition.y = transform.position.y;
                yield return MovePathRoutine(new[] { waitPosition }, null);

                Vector3 inward = doorInsidePosition - doorOutsidePosition;
                inward.y = 0f;
                if (inward.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(inward);
                PlayIdleAnimation();
                IsWaitingForGuide = true;

                while (!canGoToSeat())
                {
                    yield return null;
                }

                IsWaitingForGuide = false;

                // 직원이 고른 테이블로 자리가 바뀌었을 수 있습니다.
                if (resolveSeat != null)
                {
                    (int chosenTableId, Transform chosenSeat) = resolveSeat();
                    if (chosenSeat != null)
                    {
                        tableId = chosenTableId;
                        seatTransform = chosenSeat;
                    }
                }
            }

            MoveToSeat(tableId, seatIdx, seatTransform, () => Sit(onSeated));
        }

        /// <summary>가게 안쪽 방향(문 바깥 → 문 안쪽)입니다. 바깥에서 들어온 손님만 알 수 있습니다.</summary>
        public bool TryGetInwardDirection(out Vector3 inward)
        {
            inward = doorInsidePosition - doorOutsidePosition;
            inward.y = 0f;
            if (!hasOutdoorRoute || inward.sqrMagnitude < 0.001f) return false;
            inward.Normalize();
            return true;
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
            StartCoroutine(MovePathRoutine(path, onComplete, AllOutdoorLegs));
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
        /// 손님을 바닥에 세웁니다. 사람 모델(Man_*·Girl_* 17개)은 루트 기준점이 발바닥에 있어서(2026-11-27 측정:
        /// 서 있을 때 발바닥이 루트에서 -1.6~+1.0cm, 걸을 때 -3.1~+1.1cm) 루트를 바닥 높이에 그대로 둡니다.
        /// 예전에는 발목뼈를 바닥에 맞춰서, 발목~발바닥 거리(6~9cm)만큼 발이 떠 있었습니다.
        /// 사람 뼈대가 없는 모델만 렌더러 아래 끝으로 맞춥니다.
        /// </summary>
        public void SnapFeetToFloor(float floorY)
        {
            floorHeightY = floorY;

            if (HasHumanoidAnimator())
            {
                Vector3 position = transform.position;
                position.y = floorY;
                transform.position = position;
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

        private bool HasHumanoidAnimator()
        {
            if (characterAnimators == null) return false;

            foreach (Animator animator in characterAnimators)
            {
                if (animator != null && animator.avatar != null && animator.avatar.isHuman)
                {
                    return true;
                }
            }

            return false;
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

        /// <summary>
        /// to 가 NavMesh 밖이면 가장 가까운 NavMesh 위 점으로 옮깁니다(높이는 건드리지 않음). 가장자리를 따라
        /// 미끄러지듯 걷게 되어 멈춰 서지 않습니다. to 가 NavMesh 위면 그대로 둡니다(경로 꺾임점은 가장자리 위에
        /// 있어서, 가장자리에 닿기만 해도 막힌 것으로 보면 손님이 그 자리에 멈춰 섰습니다).
        /// </summary>
        private static Vector3 KeepOnNavMesh(Vector3 to)
        {
            Vector3 flatTo = new Vector3(to.x, 0f, to.z);
            if (NavMesh.SamplePosition(flatTo, out NavMeshHit _, 0.05f, NavMesh.AllAreas)) return to;
            if (!NavMesh.SamplePosition(flatTo, out NavMeshHit nearest, 0.5f, NavMesh.AllAreas)) return to;

            return new Vector3(nearest.position.x, to.y, nearest.position.z);
        }

        /// <summary>모든 구간이 가게 밖인 경로(줄 서기·줄에서 문까지·돌아가기)에 씁니다.</summary>
        private static readonly System.Func<int, bool> AllOutdoorLegs = _ => true;

        /// <param name="isOutdoorLeg">
        /// 요청한 경로의 몇 번째 점으로 가는 구간이 가게 밖인지 알려 줍니다(2026-11-27). 밖은 outdoorWalkSpeed,
        /// 안은 walkSpeed 로 걷습니다. 없으면 모두 가게 안입니다.
        /// </param>
        /// <param name="straightLegs">
        /// 앞에서부터 이만큼의 구간은 길찾기 없이 곧장 걷습니다(일어나서 의자 옆으로 빠지기, 앉기 시작 자리까지 마지막 몇 걸음).
        /// </param>
        private IEnumerator MovePathRoutine(
            Vector3[] path,
            System.Action onComplete,
            System.Func<int, bool> isOutdoorLeg = null,
            int straightLegs = 0
        )
        {
            isMoving = true;
            PlayWalkAnimation();
            lastWalkPhase = 0f;

            path = ResolveNavigationPath(path, straightLegs, out int[] legOfPoint, out bool[] fromNavMesh);
            float appliedSpeed = -1f;

            for (int pathIndex = 0; pathIndex < path.Length; pathIndex++)
            {
                bool outdoor = isOutdoorLeg != null && isOutdoorLeg(legOfPoint[pathIndex]);
                float moveSpeed = outdoor ? Placement.outdoorWalkSpeed : Placement.walkSpeed;
                if (!Mathf.Approximately(moveSpeed, appliedSpeed))
                {
                    SetWalkAnimationSpeed(moveSpeed);
                    appliedSpeed = moveSpeed;
                }

                Vector3 target = path[pathIndex];
                float startRootY = transform.position.y;
                float targetRootY = GetTargetRootHeight(target);
                bool onNavMeshLeg = fromNavMesh[pathIndex];
                bool followExactly = onNavMeshLeg || legOfPoint[pathIndex] < straightLegs;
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

                    Vector3 nextPosition = GetNextWalkPosition(flatDelta, moveSpeed, onNavMeshLeg, followExactly);
                    nextPosition.y = floorHeightY;
                    transform.position = nextPosition;

                    PlayFootstepOnContact();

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
        /// 이번 구간 끝점에서의 루트 높이입니다. 지금 루트와 바닥 사이 간격을 유지하고,
        /// 1층 이동 중 잘못 검출된 상층 메시로 순간 상승하지 않게 ±0.25m 안으로 막습니다.
        /// </summary>
        private float GetTargetRootHeight(Vector3 target)
        {
            float startRootY = transform.position.y;
            float startSurfaceY = RestaurantFloorUtility.ResolveFloorHeight(
                transform.position, Placement, Placement.floorSamplePadding);
            float targetRootY = RestaurantFloorUtility.ResolveFloorHeight(
                target, Placement, Placement.floorSamplePadding) + (startRootY - startSurfaceY);
            return Mathf.Clamp(targetRootY, startRootY - 0.25f, startRootY + 0.25f);
        }

        /// <summary>
        /// 한 프레임 걸은 뒤의 위치(높이 제외)를 정하고, 걷는 방향으로 몸을 돌립니다.
        /// - 장애물 피하기: NavMesh 로 찾은 구간·일부러 곧장 걷는 구간(followExactly)에서는 쓰지 않습니다(2026-11-27).
        ///   NavMesh 경로는 이미 테이블·의자를 피해 있어서, 같이 쓰면 경로 옆 가구에 걸려 지그재그로 걷거나 맴돌았습니다.
        /// - 손님끼리 비켜 가기: 항상 씁니다.
        /// - NavMesh 구간에서 비켜 가다 NavMesh 밖으로 밀리면, 비켜 가기를 빼고 다음 꺾임점 쪽으로 걸은 자리를
        ///   가장 가까운 NavMesh 위로 옮깁니다(문 옆 Table_6 의자를 스치던 문제).
        /// </summary>
        private Vector3 GetNextWalkPosition(Vector3 flatDelta, float moveSpeed, bool onNavMeshLeg, bool followExactly)
        {
            float stepLength = Mathf.Min(flatDelta.magnitude, moveSpeed * Time.deltaTime);
            Vector3 moveDirection = followExactly
                ? flatDelta.normalized
                : GetObstacleAvoidanceDirection(flatDelta.normalized);
            moveDirection = GetCrowdSeparatedDirection(moveDirection);
            if (moveDirection.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(moveDirection),
                    12f * Time.deltaTime);
            }

            Vector3 nextPosition = transform.position + moveDirection.normalized * stepLength;
            if (nextPosition.x != nextPosition.x || nextPosition.z != nextPosition.z)
            {
                nextPosition = transform.position;
            }

            if (onNavMeshLeg && HorizontalDistance(KeepOnNavMesh(nextPosition), nextPosition) > 0.001f)
            {
                nextPosition = KeepOnNavMesh(transform.position + flatDelta.normalized * stepLength);
            }

            return nextPosition;
        }

        /// <summary>
        /// 베이크된 NavMesh가 있으면 코너 경로를 사용하고, 없으면 기존 목적지에
        /// 로컬 Collider 회피를 적용합니다.
        /// </summary>
        /// <param name="legOfPoint">돌려준 경로의 각 점이 요청한 경로의 몇 번째 점으로 가는 길인지입니다.</param>
        /// <param name="fromNavMesh">
        /// 돌려준 경로의 각 점이 NavMesh 로 찾은 길인지입니다. straightLegs(일부러 곧장 걷는 구간)와
        /// 길을 못 찾아 직선으로 가는 구간은 false 입니다.
        /// </param>
        private Vector3[] ResolveNavigationPath(
            Vector3[] requestedPath,
            int straightLegs,
            out int[] legOfPoint,
            out bool[] fromNavMesh)
        {
            if (requestedPath == null || requestedPath.Length == 0)
            {
                legOfPoint = new int[0];
                fromNavMesh = new bool[0];
                return requestedPath ?? new Vector3[0];
            }

            List<Vector3> resolved = new List<Vector3>();
            List<int> legs = new List<int>();
            List<bool> navMeshPoints = new List<bool>();
            Vector3 current = transform.position;

            for (int leg = 0; leg < requestedPath.Length; leg++)
            {
                Vector3 destination = requestedPath[leg];
                if (leg < straightLegs)
                {
                    resolved.Add(destination);
                    legs.Add(leg);
                    navMeshPoints.Add(false);
                    current = destination;
                    continue;
                }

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
                        // 지금 자리가 NavMesh 밖(일어난 자리 등)이면 가장 가까운 NavMesh 점부터 밟고 갑니다.
                        // 첫 꺾임점으로 곧장 가면 그 사이 가구를 가로지를 수 있습니다.
                        int firstCorner = HorizontalDistance(current, navPath.corners[0]) > 0.1f ? 0 : 1;
                        for (int i = firstCorner; i < navPath.corners.Length; i++)
                        {
                            resolved.Add(navPath.corners[i]);
                            legs.Add(leg);
                            navMeshPoints.Add(true);
                        }
                        // 다음 구간은 손님이 실제로 도착하는 곳(NavMesh 위 끝점)에서 길을 찾습니다(2026-11-27).
                        // 예전에는 요청한 점에서 찾아서, 그 점이 가구 안쪽이면 실제 도착점에서 다음 경로 첫 꺾임점까지
                        // 곧장 걸으며 가구를 가로질렀습니다(문 옆 Table_6 의자).
                        current = navPath.corners[navPath.corners.Length - 1];
                        continue;
                    }
                }

                resolved.Add(destination);
                legs.Add(leg);
                navMeshPoints.Add(false);
                current = destination;
            }

            legOfPoint = legs.ToArray();
            fromNavMesh = navMeshPoints.ToArray();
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

            // 미는 힘은 가까울수록 세게(거리에 따른 weight 합, 최대 1) 줍니다(2026-11-27). 예전에는 방향만 남기고
            // 항상 최대 힘으로 밀어서, 범위 끝(0.65m)에 걸친 두 손님이 좁은 통로에서 서로 밀어내며 맴돌았습니다.
            return (desiredDirection +
                    Vector3.ClampMagnitude(separation, 1f) * Placement.guestSeparationStrength)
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

        /// <summary>
        /// 제자리에 서 있는 동작(idle1)을 재생합니다. Pop System 남/녀 컨트롤러에 있는 상태입니다.
        /// 없으면 예전처럼 동작을 멈춥니다.
        /// </summary>
        public void PlayIdleAnimation()
        {
            if (characterAnimators == null || characterAnimators.Length == 0)
            {
                characterAnimators = GetComponentsInChildren<Animator>(true);
            }

            int idleState = Animator.StringToHash("Base Layer.idle1");
            foreach (Animator animator in characterAnimators)
            {
                if (animator == null || animator.runtimeAnimatorController == null) continue;
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.speed = 1f;
                if (animator.HasState(0, idleState))
                {
                    animator.CrossFade(idleState, 0.2f, 0, UnityEngine.Random.value);
                }
                else
                {
                    animator.speed = 0f;
                }
            }
        }

        /// <summary>걷기 동작을 이동 속도에 맞춰 틉니다. 이동 속도가 걷기 동작 속도와 같으면 1배입니다.</summary>
        private void SetWalkAnimationSpeed(float moveSpeed)
        {
            if (characterAnimators == null) return;
            float groundSpeed = GuestAnimationTuning.WalkClipGroundSpeed * Mathf.Max(transform.lossyScale.y, 0.01f);
            float animationSpeed = moveSpeed / groundSpeed;
            foreach (Animator animator in characterAnimators)
            {
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    animator.speed = animationSpeed;
                }
            }
        }

        /// <summary>
        /// 걷기 동작에서 발이 땅에 닿는 지점을 지날 때 발소리를 냅니다(2026-11-27).
        /// 예전에는 걸은 거리(footstepStrideLength)마다 내서 동작과 소리가 따로 놀았습니다.
        /// </summary>
        private void PlayFootstepOnContact()
        {
            Animator animator = null;
            foreach (Animator candidate in characterAnimators)
            {
                if (candidate != null && candidate.isActiveAndEnabled)
                {
                    animator = candidate;
                    break;
                }
            }
            if (animator == null) return;

            float phase = Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
            bool wrapped = phase < lastWalkPhase;
            foreach (float contact in GuestAnimationTuning.FootContactPhases)
            {
                bool crossed = wrapped
                    ? contact > lastWalkPhase || contact <= phase
                    : contact > lastWalkPhase && contact <= phase;
                if (crossed)
                {
                    AudioManager.Instance.PlayFootstep(isFemale, transform.position);
                    break;
                }
            }
            lastWalkPhase = phase;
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
