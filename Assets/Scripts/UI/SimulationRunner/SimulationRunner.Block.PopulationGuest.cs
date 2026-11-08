using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// PopulationGuest 블록 실행 기능입니다.
    ///
    /// 주요 기능
    /// - 남녀 손님 수 계산값 사용
    /// - 생성 순서 무작위 배치
    /// - 생성 간격에 따라 한 명씩 생성
    /// - 생성된 전체 손님에게 후속 블록 적용
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// PopulationGuest 명령을 실행하고
        /// 전체 손님 생성 후 인원 확인 대화를 진행합니다.
        /// </summary>
        private IEnumerator ExecutePopulationGuestBlock(
            CommandData cmd
        )
        {
            if (guestCanvasObj != null)
            {
                Destroy(guestCanvasObj);
                guestCanvasObj = null;
            }

            yield return StartCoroutine(
                SpawnPopulationGuests(cmd)
            );

            // 팀 전원이 바깥에서 걸어와 대기 위치에 도착한 뒤에 인사 대화를 시작합니다.
            yield return StartCoroutine(WaitForTeamArrival(currentTeamGuests));

            int populationTotal =
                currentTeamGuests.Count;

            if (populationTotal > 0)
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
                    $"손님: {populationTotal}명이에요.\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideGuestSubtitle();

                ShowSubtitle(
                    $"주방장: 네, {populationTotal}분 자리 준비해 드리겠습니다.\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideSubtitle();
            }
        }

        /// <summary>
        /// PopulationGuest 명령에 저장된 성별 수와 생성 간격을 사용해
        /// 손님을 한 명씩 순차적으로 생성합니다.
        /// </summary>
        private IEnumerator SpawnPopulationGuests(
            CommandData cmd
        )
        {
            currentTeamGuests.Clear();
            PickOutdoorSpawnForNewTeam();

            int femaleCount =
                Mathf.Max(0, cmd.femaleCount);

            int maleCount =
                Mathf.Max(0, cmd.maleCount);

            int requestedTotal =
                Mathf.Max(0, cmd.totalGuestCount);

            if (requestedTotal <= 0)
            {
                requestedTotal =
                    Mathf.Max(0, cmd.count);
            }

            if (
                femaleCount == 0 &&
                maleCount == 0 &&
                requestedTotal > 0
            )
            {
                femaleCount =
                    requestedTotal / 2;

                maleCount =
                    requestedTotal - femaleCount;
            }

            int genderTotal =
                femaleCount + maleCount;

            if (
                requestedTotal > 0 &&
                genderTotal != requestedTotal
            )
            {
                maleCount =
                    Mathf.Max(
                        0,
                        requestedTotal - femaleCount
                    );

                genderTotal =
                    femaleCount + maleCount;
            }

            if (genderTotal <= 0)
            {
                Debug.LogWarning(
                    "[PopulationGuest] 생성할 손님 수가 0명입니다."
                );

                yield break;
            }

            float spawnInterval =
                Mathf.Max(
                    0.1f,
                    cmd.spawnInterval
                );

            List<bool> genderOrder =
                new List<bool>(genderTotal);

            for (int i = 0; i < femaleCount; i++)
            {
                genderOrder.Add(true);
            }

            for (int i = 0; i < maleCount; i++)
            {
                genderOrder.Add(false);
            }

            for (
                int i = genderOrder.Count - 1;
                i > 0;
                i--
            )
            {
                int randomIndex =
                    Random.Range(0, i + 1);

                bool temp = genderOrder[i];

                genderOrder[i] =
                    genderOrder[randomIndex];

                genderOrder[randomIndex] = temp;
            }

            Debug.Log(
                $"[PopulationGuest] 총 {genderTotal}명 생성 시작 " +
                $"(여성 {femaleCount}명, 남성 {maleCount}명, " +
                $"간격 {spawnInterval:0.##}초)"
            );

            for (
                int i = 0;
                i < genderOrder.Count;
                i++
            )
            {
                bool isFemale =
                    genderOrder[i];

                TestGuest guest =
                    CreatePopulationGuest(
                        isFemale,
                        i
                    );

                if (guest != null)
                {
                    activeGuests.Add(guest);
                    currentTeamGuests.Add(guest);
                }

                Debug.Log(
                    $"[PopulationGuest] {i + 1}/" +
                    $"{genderTotal}번째 " +
                    $"{(isFemale ? "여성" : "남성")} " +
                    "손님 생성"
                );

                if (i < genderOrder.Count - 1)
                {
                    yield return new WaitForSeconds(
                        spawnInterval
                    );
                }
            }

            Debug.Log(
                "[PopulationGuest] 모든 손님 생성 완료"
            );

            // 같이 생성된 손님은 한 세트로 묶어서, 테이블 배정 시
            // 흩어지지 않고 함께 앉거나 함께 대기하도록 기록합니다.
            if (currentTeamGuests.Count > 0)
            {
                guestTeams.Add(new List<TestGuest>(currentTeamGuests));
            }
        }

        /// <summary>
        /// PopulationGuest용 손님 오브젝트 한 명을 생성합니다.
        /// </summary>
        private TestGuest CreatePopulationGuest(
            bool isFemale,
            int localIndex,
            int teamMemberIndex = -1
        )
        {
            GameObject prefabToUse = GetRandomGuestPrefab(isFemale);

            GameObject guestObj;

            if (prefabToUse != null)
            {
                guestObj =
                    Instantiate(prefabToUse);
            }
            else if (guestPrefab != null)
            {
                guestObj =
                    Instantiate(guestPrefab);
            }
            else
            {
                guestObj =
                    GameObject.CreatePrimitive(
                        PrimitiveType.Capsule
                    );

                ApplyFallbackColor(
                    guestObj.GetComponent<Renderer>(),
                    isFemale
                        ? Color.magenta
                        : Color.blue
                );
            }

            populationGuestSequence++;

            guestObj.name =
                isFemale
                    ? $"PopulationFemaleGuest_{populationGuestSequence}"
                    : $"PopulationMaleGuest_{populationGuestSequence}";

            if (guestSpawnPoint != null)
            {
                int column = localIndex % 4;
                int row = localIndex / 4;

                Vector3 offset =
                    guestSpawnPoint.right *
                    (column * 0.7f) -
                    guestSpawnPoint.forward *
                    (row * 0.7f);

                guestObj.transform.position =
                    guestSpawnPoint.position + offset;

                guestObj.transform.rotation =
                    guestSpawnPoint.rotation;
            }
            else
            {
                int column = localIndex % 4;
                int row = localIndex / 4;

                guestObj.transform.position =
                    new Vector3(
                        -3f + (column * 0.7f),
                        0f,
                        -3f - (row * 0.7f)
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
            BeginOutdoorArrival(guest, localIndex, teamMemberIndex);

            return guest;
        }

        /// <summary>
        /// 기본 Capsule 손님 생성 시 성별 구분 색상을 적용합니다.
        /// </summary>
        private void ApplyFallbackColor(
            Renderer renderer,
            Color color
        )
        {
            if (renderer == null)
            {
                return;
            }

            Shader shader =
                Shader.Find(
                    "Universal Render Pipeline/Lit"
                );

            if (shader != null)
            {
                Material mat =
                    new Material(shader);

                mat.SetColor(
                    "_BaseColor",
                    color
                );

                renderer.sharedMaterial = mat;
            }
            else
            {
                renderer.material.color = color;
            }
        }
    }
}
