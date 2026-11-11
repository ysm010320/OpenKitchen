using UnityEngine;
using UnityEngine.SceneManagement;
using Simulation.Compiler;

namespace NodeSystem
{
    /// <summary>
    /// 현재 블록 그래프를 실행 명령 JSON으로 변환하고,
    /// PlayerPrefs에 저장한 뒤 VR 시뮬레이션 씬으로 이동합니다.
    /// </summary>
    public class RunButton : MonoBehaviour
    {
        [Header("실행할 시뮬레이션 씬")]
        public string targetSceneName =
            "VRSimulationScene";

        /// <summary>
        /// 현재 노드 그래프를 컴파일하여 시뮬레이션을 실행합니다.
        ///
        /// 처리 순서:
        /// 1. 노드 그래프를 JSON으로 컴파일
        /// 2. 명령이 비어 있는지 검사
        /// 3. PlayerPrefs에 최신 JSON 저장
        /// 4. 저장 결과 검증
        /// 5. VR 시뮬레이션 씬으로 이동
        /// </summary>
        public void ExecuteSimulation()
        {
            BlockEditorProjectStorage.SaveAll();

            Debug.Log(
                "[RunButton] 그래프 컴파일 시작"
            );

            string json =
                GraphCompiler.CompileGraphToJSON();

            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogError(
                    "[RunButton] 그래프 컴파일 결과가 " +
                    "비어 있습니다."
                );
                return;
            }

            if (json == "{\"commands\":[]}")
            {
                Debug.LogError(
                    "[RunButton] 실행할 명령이 없습니다. " +
                    "블록과 연결선을 확인하세요."
                );
                return;
            }

            Debug.Log(
                "[RunButton] 컴파일된 최신 JSON\n" +
                json
            );

            // 최신 시뮬레이션 명령을 반드시 저장합니다.
            PlayerPrefs.SetString(
                "SimulationData",
                json
            );
            PlayerPrefs.SetString(
                "SimulationDataSource",
                "BlockEditor"
            );

            PlayerPrefs.Save();

            // 저장된 값이 실제로 같은지 다시 확인합니다.
            string savedJson =
                PlayerPrefs.GetString(
                    "SimulationData",
                    string.Empty
                );

            if (savedJson != json)
            {
                Debug.LogError(
                    "[RunButton] SimulationData 저장에 " +
                    "실패했습니다."
                );
                return;
            }

            Debug.Log(
                "[RunButton] SimulationData 저장 성공\n" +
                savedJson
            );

            if (
                string.IsNullOrWhiteSpace(
                    targetSceneName
                )
            )
            {
                Debug.LogError(
                    "[RunButton] Target Scene Name이 " +
                    "비어 있습니다."
                );
                return;
            }

            if (
                !Application.CanStreamedLevelBeLoaded(
                    targetSceneName
                )
            )
            {
                Debug.LogError(
                    "[RunButton] Build Settings에서 " +
                    $"'{targetSceneName}' 씬을 찾을 수 없습니다."
                );
                return;
            }

            Debug.Log(
                $"[RunButton] {targetSceneName} 씬으로 이동"
            );

            if (targetSceneName == "VRSimulationScene")
            {
                LoadingScreen.LoadScene(
                    targetSceneName,
                    LoadingScreen.Kind.Simulation
                );
                return;
            }

            SceneManager.LoadScene(
                targetSceneName
            );
        }
    }
}
