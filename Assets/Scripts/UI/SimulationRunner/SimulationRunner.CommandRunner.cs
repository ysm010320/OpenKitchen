using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// 블록 명령 배열을 순서대로 실행하는 명령 분배 기능입니다.
    ///
    /// 각 블록 타입은 전용 실행 함수로 전달되어
    /// 기능별 파일에서 처리됩니다.
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 전달받은 명령을 앞에서부터 순차적으로 실행합니다.
        /// 현재 명령이 끝난 뒤 다음 블록으로 이동합니다.
        /// </summary>
        private IEnumerator ExecuteCommands(
            CommandData[] rawCommands
        )
        {
            CommandData[] commands = rawCommands;

            // 로딩 화면이 다 걷힌 뒤에 시뮬레이션을 시작한다.
            while (LoadingScreen.IsShowing) yield return null;

            ResetSimulationResultTracking(commands);
            complaintRules.Clear();
            foreach (CommandData command in commands)
            {
                if (command != null &&
                    (command.type == "FoodComplaint" ||
                     command.type == "ComplaintRule"))
                {
                    RegisterComplaintRule(command);
                }
            }

            Debug.Log(
                $"[SimulationRunner] 명령 수: " +
                $"{commands.Length}"
            );

            foreach (CommandData cmd in commands)
            {
                Debug.Log(
                    $"SimulationRunner: 명령어 " +
                    $"[{cmd.type}] 실행 시작"
                );

                switch (cmd.type)
                {
                    case "GuestArrival":
                        StartCoroutine(ExecuteGuestArrivalBlock(cmd));
                        yield return null;
                        break;

                    case "GuestOrder":
                        yield return StartCoroutine(
                            ExecuteGuestOrderBlock(cmd)
                        );
                        break;

                    case "SeatGuest":
                        yield return StartCoroutine(
                            ExecuteAutoSeatBlock(cmd)
                        );
                        break;

                    case "CookFood":
                        yield return StartCoroutine(
                            ExecuteCookFoodBlock(cmd)
                        );
                        break;

                    case "ServeAndEat":
                        yield return StartCoroutine(
                            ExecuteServeAndEatBlock(cmd)
                        );
                        break;

                    case "Wait":
                        yield return new WaitForSeconds(
                            Mathf.Max(0f, cmd.count)
                        );
                        break;

                    case "FoodComplaint":
                    case "ComplaintRule":
                        RegisterComplaintRule(cmd);
                        break;

                    case "PopulationGuest":
                        yield return StartCoroutine(
                            ExecutePopulationGuestBlock(cmd)
                        );
                        break;

                    case "SpawnGuest":
                        yield return StartCoroutine(
                            ExecuteSpawnGuestBlock(cmd)
                        );
                        break;

                    case "ChooseFood":
                        yield return StartCoroutine(
                            ExecuteChooseFoodBlock(cmd)
                        );
                        break;

                    case "OrderFood":
                        yield return StartCoroutine(
                            ExecuteOrderFoodBlock(cmd)
                        );
                        break;

                    case "MoveToTable":
                        yield return StartCoroutine(
                            ExecuteMoveToTableBlock(cmd)
                        );
                        break;

                    case "Sit":
                        yield return StartCoroutine(
                            ExecuteSitBlock(cmd)
                        );
                        break;

                    case "MakeFood":
                        yield return StartCoroutine(
                            ExecuteMakeFoodBlock(cmd)
                        );
                        break;

                    case "WaitFood":
                        yield return StartCoroutine(
                            ExecuteWaitFoodBlock(cmd)
                        );
                        break;

                    case "WaitNextGuest":
                        yield return StartCoroutine(
                            ExecuteWaitNextGuestBlock(cmd)
                        );
                        break;

                    case "EatFood":
                        yield return StartCoroutine(
                            ExecuteEatFoodBlock(cmd)
                        );
                        break;

                    default:
                        Debug.LogWarning(
                            $"알 수 없는 명령어: {cmd.type}"
                        );
                        break;
                }

                Debug.Log(
                    $"SimulationRunner: 명령어 " +
                    $"[{cmd.type}] 완료"
                );

                yield return new WaitForSeconds(0.5f);
            }

            Debug.Log(
                "SimulationRunner: 시뮬레이션의 " +
                "모든 명령이 종료되었습니다."
            );

            // 정원 초과 등으로 좌석을 못 받아 주문/식사 흐름을 한 번도 타지
            // 못한 손님은 정상 퇴장 로직이 절대 호출되지 않아 결과 씬 전환
            // 조건이 영원히 충족되지 않습니다. 모든 명령이 끝난 뒤에는
            // 아직 남아있는 손님을 전부 강제로 내보냅니다.
            SendRemainingGuestsHome();

            // 추가 입장이 완전히 끝나고 마지막 손님이 출구까지 이동하여
            // 실제 오브젝트가 제거된 뒤에만 결과 씬으로 이동합니다.
            yield return new WaitUntil(() =>
                arrivalSequenceCompleted &&
                activeGuests.TrueForAll(guest => guest == null) &&
                FindObjectsByType<TestGuest>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None).Length == 0);
            yield return null;

            if (simulationResultFinishing)
                yield break;

            if (simulationTimeLimitActive)
            {
                // 운영시간이 남아 있으면 기다렸다가 EndSimulationAtTimeLimit에서 끝냅니다.
                ShowSubtitle("손님이 모두 나갔어요.\n운영시간이 끝나면 결과로 넘어가요.");
                Debug.Log("[SimulationRunner] 모든 손님 퇴장 완료 - 운영시간 종료까지 대기");
                yield break;
            }

            simulationResultFinishing = true;
            SaveSimulationResultReport();
            Debug.Log("[SimulationRunner] 모든 손님 퇴장 완료 - ResultScene 이동");
            LoadingScreen.LoadScene("ResultScene", LoadingScreen.Kind.Result);
        }

        /// <summary>
        /// 어떤 이유로든 정상 퇴장 로직을 타지 못하고 씬에 남아있는 손님을
        /// 전부 찾아 출구로 내보냅니다.
        /// </summary>
        private void SendRemainingGuestsHome()
        {
            // 줄에 선 손님은 문을 지나지 않고 그대로 돌아갑니다.
            AbandonAllQueuedTeams();

            Vector3 exitPosition = guestSpawnPoint != null
                ? guestSpawnPoint.position
                : transform.position;

            TestGuest[] remainingGuests = FindObjectsByType<TestGuest>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

            foreach (TestGuest guest in remainingGuests)
            {
                if (guest == null || guest.State == GuestState.Leaving)
                {
                    continue;
                }

                TestGuest leavingGuest = guest;
                activeGuests.Remove(leavingGuest);
                leavingGuest.SetState(GuestState.Leaving);
                leavingGuest.LeaveRestaurant(exitPosition, () =>
                {
                    if (leavingGuest != null)
                    {
                        Destroy(leavingGuest.gameObject);
                    }
                });
            }
        }
    }
}
