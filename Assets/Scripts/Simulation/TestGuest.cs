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

        private void Awake()
        {
            characterAnimators = GetComponentsInChildren<Animator>(true);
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

            Vector3 target = seatTransform.position;
            target.y = transform.position.y;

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
            StartCoroutine(
                WaitRoutine(
                    1f,
                    () =>
                    {
                        SetState(
                            GuestState.WaitingForOrder
                        );
                        onComplete?.Invoke();
                    }
                )
            );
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
            SetState(GuestState.Leaving);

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

        /// <summary>
        /// 캐릭터마다 다른 루트 피벗 높이를 렌더러 발끝 기준으로 보정해 처음부터 바닥에 붙였음.
        /// </summary>
        public void SnapFeetToFloor(float floorY)
        {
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
        }

        private IEnumerator MovePathRoutine(
            Vector3[] path,
            System.Action onComplete
        )
        {
            isMoving = true;
            PlayWalkAnimation();

            foreach (Vector3 target in path)
            {
                while (
                    Vector3.Distance(
                        transform.position,
                        target
                    ) > 0.1f
                )
                {
                    Vector3 moveDirection = target - transform.position;
                    moveDirection.y = 0f;
                    if (moveDirection.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.Slerp(
                            transform.rotation,
                            Quaternion.LookRotation(moveDirection),
                            12f * Time.deltaTime
                        );
                    }

                    transform.position =
                        Vector3.MoveTowards(
                            transform.position,
                            target,
                            3f * Time.deltaTime
                        );

                    yield return null;
                }
            }

            isMoving = false;
            StopCharacterAnimation();
            onComplete?.Invoke();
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
