using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// SpawnGuest 블록 실행 기능입니다.
    ///
    /// 주요 기능
    /// - 지정된 남성 및 여성 손님 생성
    /// - 생성 위치 배치
    /// - 손님 수 확인 대화 실행
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// SpawnGuest 명령에 저장된 수만큼 손님을 생성하고
        /// 입장 인원 확인 대화를 진행합니다.
        /// </summary>
        private IEnumerator ExecuteSpawnGuestBlock(
            CommandData cmd
        )
        {
            if (guestCanvasObj != null)
            {
                Destroy(guestCanvasObj);
                guestCanvasObj = null;
            }

            int fCount = cmd.femaleCount;
            int mCount = cmd.maleCount;

            if (fCount == 0 && mCount == 0)
            {
                fCount = cmd.count / 2;
                mCount = cmd.count - fCount;
            }

            int totalToSpawn =
                fCount + mCount;

            currentTeamGuests.Clear();
            PickOutdoorSpawnForNewTeam();

            for (int i = 0; i < totalToSpawn; i++)
            {
                GameObject guestObj;
                bool isFemale = i < fCount;

                GameObject prefabToUse = GetRandomGuestPrefab(isFemale);

                if (prefabToUse != null)
                {
                    guestObj =
                        Instantiate(prefabToUse);

                    guestObj.name =
                        isFemale
                            ? $"FemaleGuest_{i}"
                            : $"MaleGuest_{i}";
                }
                else if (guestPrefab != null)
                {
                    guestObj =
                        Instantiate(guestPrefab);

                    guestObj.name =
                        $"Guest_{i}";
                }
                else
                {
                    guestObj =
                        GameObject.CreatePrimitive(
                            PrimitiveType.Capsule
                        );

                    guestObj.name =
                        $"Guest_{i}";
                }

                if (guestSpawnPoint != null)
                {
                    guestObj.transform.position =
                        guestSpawnPoint.position +
                        new Vector3(
                            i * 0.8f,
                            0f,
                            0f
                        );

                    guestObj.transform.rotation =
                        guestSpawnPoint.rotation;
                }
                else
                {
                    guestObj.transform.position =
                        new Vector3(
                            -3f,
                            0f,
                            -3f + (i * 0.8f)
                        );
                }

                TestGuest guest =
                    guestObj.GetComponent<TestGuest>();

                if (guest == null)
                {
                    guest =
                        guestObj.AddComponent<TestGuest>();
                }

                ConfigureGuest(guest);
                guest.isFemale = isFemale;

                guest.SnapFeetToFloor(
                    GetRestaurantFloorHeight(guestObj.transform.position)
                );

                // 바깥 스폰점이 있으면 거기서 생성해 문을 지나 지금 위치(대기 위치)까지 걸어오게 합니다.
                BeginOutdoorArrival(guest, i);

                activeGuests.Add(guest);
                currentTeamGuests.Add(guest);
            }

            // 같이 생성된 손님은 한 세트로 묶어서, 테이블 배정 시
            // 흩어지지 않고 함께 앉거나 함께 대기하도록 기록합니다.
            if (currentTeamGuests.Count > 0)
            {
                guestTeams.Add(new List<TestGuest>(currentTeamGuests));
            }

            // 팀 전원이 대기 위치에 도착한 뒤에 인사 대화를 시작합니다.
            yield return StartCoroutine(WaitForTeamArrival(currentTeamGuests));

            yield return new WaitForSeconds(1f);

            if (activeGuests.Count > 0)
            {
                CreateGuestSubtitleUI(
                    currentTeamGuests[0].transform
                );

                ShowSubtitle(
                    "주방장: 어서 오세요. 몇 분이신가요?\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideSubtitle();

                ShowGuestSubtitle(
                    $"손님: {cmd.count}명이에요.\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideGuestSubtitle();

                ShowSubtitle(
                    $"주방장: 네, {cmd.count}분 자리 준비해 드리겠습니다.\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideSubtitle();
            }
        }
    }
}
