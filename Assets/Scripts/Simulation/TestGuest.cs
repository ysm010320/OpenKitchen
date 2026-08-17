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
            transform.position = new Vector3(
                transform.position.x,
                transform.position.y - 0.5f,
                transform.position.z
            );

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

            transform.position += Vector3.up * 0.5f;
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

        private IEnumerator MovePathRoutine(
            Vector3[] path,
            System.Action onComplete
        )
        {
            isMoving = true;

            foreach (Vector3 target in path)
            {
                while (
                    Vector3.Distance(
                        transform.position,
                        target
                    ) > 0.1f
                )
                {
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
            onComplete?.Invoke();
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
