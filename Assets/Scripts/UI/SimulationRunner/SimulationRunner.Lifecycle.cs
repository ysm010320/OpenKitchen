using NodeSystem;
using UnityEngine;
using Unity.XR.CoreUtils;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 시작 및 초기 실행 흐름을 담당
    ///
    /// 주요 기능
    /// - 환경 기준점 검색
    /// - 플레이어 이동 활성화
    /// - 주방과 테이블 생성
    /// - 저장된 명령 데이터 불러오기
    /// - 명령 실행 코루틴 시작
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 시뮬레이션 시작에 필요한 환경과 UI를 준비하고,
        /// PlayerPrefs에 저장된 명령을 불러와 실행
        /// </summary>
        private void Start()
        {
            // 게임 글꼴(HiKR ExtraBold)을 시작할 때 한 번 정합니다. 시뮬레이션 글자와 새 창이 모두 이 글꼴로 만들어집니다.
            // (예전에는 매 프레임 캔버스를 훑어 예전 글자를 TMP 로 덮어 그렸습니다. 2026-11-20 처음부터 TMP 로 만들도록 바꿈)
            HudWindow.SetFont(simulationUIFont);
            TMPUIRuntimeConverter.ConfigureFont(simulationUIFont);

            CreateEnvironment();
            RestaurantFloorColliderBuilder.EnsureRestaurantFloorColliders();
            SetupRestaurantChatter();

            XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(
                FindObjectsInactive.Exclude
            );
            Camera trackingCamera =
                xrOrigin != null ? xrOrigin.Camera : Camera.main;

            if (trackingCamera != null)
            {
                Transform xrRoot =
                    xrOrigin != null
                        ? xrOrigin.transform
                        : trackingCamera.transform.root;
                xrRoot.rotation = Quaternion.identity;

                PlayerLocomotion loco =
                    xrRoot.GetComponent<PlayerLocomotion>();

                if (loco == null)
                {
                    loco =
                        xrRoot.gameObject.AddComponent<PlayerLocomotion>();
                }

                // Camera.main이 비활성 데스크톱 카메라를 가리키더라도
                // 머리 추적 카메라를 이동 방향과 회전 기준으로 사용합니다.
                loco.xrCamera = trackingCamera.transform;
                loco.isInteractivePhase = true;
                // VR 눈높이를 남자 손님 눈높이에 맞춥니다(손님은 식당 크기에 맞춰 키워져 있음, 2026-11-28).
                loco.avatarEyeHeight = PlayerLocomotion.MaleGuestModelEyeHeight *
                                       Mathf.Clamp(guestPlacement.scaleMultiplier, 0.5f, 1.5f);
            }

            CreateKitchen();
            SetupKitchenMode();

            for (int i = 0; i < SceneTableNames.Length; i++)
            {
                CreatePreplacedTable(i);
            }

            // 환경과 테이블이 모두 준비된 뒤 1층 전체 메시 충돌을 생성합니다.
            RestaurantFloorColliderBuilder.EnsureRestaurantObstacleColliders();

            CreateSubtitleUI();
            CreateWristMenu();

            string json =
                PlayerPrefs.GetString("SimulationData", "");

            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError(
                    "SimulationRunner: 시뮬레이션 데이터가 없습니다."
                );

                return;
            }

            Debug.Log(
                $"SimulationRunner: 데이터 로드 완료\n{json}"
            );

            CommandDataList cmdList =
                JsonUtility.FromJson<CommandDataList>(json);

            if (cmdList != null && cmdList.commands != null)
            {
                foreach (CommandData command in cmdList.commands)
                {
                    if (command == null || command.menuOptions == null) continue;
                    for (int i = 0; i < command.menuOptions.Length; i++)
                        command.menuOptions[i] = SimulationFoodMenus.Normalize(
                            command.menuOptions[i]);
                }
            }

            if (
                cmdList != null &&
                cmdList.commands != null &&
                cmdList.commands.Length > 0
            )
            {
                StartCoroutine(
                    ExecuteCommands(cmdList.commands)
                );
            }
        }
    }
}
