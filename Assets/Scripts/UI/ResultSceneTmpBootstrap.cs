using UnityEngine;
using UnityEngine.SceneManagement;

namespace Simulation.UI
{
    /// <summary>
    /// 결과 씬이 열리면 결과 보고서 창(ResultReportWindow, 2026-11-19 새 디자인)을 띄웁니다.
    /// 씬에 있던 예전 큰 흰 판(Canvas: Title_Text·Content_Root 등)은 숨깁니다.
    /// </summary>
    internal static class ResultSceneTmpBootstrap
    {
        // RuntimeInitializeOnLoadMethod는 씬이 로드될 때마다가 아니라
        // 게임 시작 시 딱 한 번만 실행됩니다. VRSimulationScene에서
        // SceneManager.LoadScene("ResultScene")으로 나중에 이 씬을 불러오는
        // 경우를 처리하려면 sceneLoaded 이벤트를 구독해서 매번 다시
        // 확인해야 합니다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterResultSheetBinding()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BindResultSheet();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindResultSheet();
        }

        private static void BindResultSheet()
        {
            if (SceneManager.GetActiveScene().name != "ResultScene") return;

            AudioManager.Instance.PlayResultScene();

            // 예전 결과 판의 글꼴(HiKR ExtraBold)을 게임 글꼴로 씁니다. 결과 씬을 바로 실행해도 시뮬레이션과 같은 글꼴이 됩니다.
            GameObject titleObject = GameObject.Find("Title_Text");
            TMPro.TMP_Text oldTitle = titleObject != null ? titleObject.GetComponent<TMPro.TMP_Text>() : null;
            if (oldTitle != null) HudWindow.SetFont(oldTitle.font);

            // 예전 결과 판은 숨기고 새 창만 씁니다.
            GameObject oldSheet = GameObject.Find("Canvas");
            if (oldSheet != null && oldSheet.transform.Find("Content_Root") != null) oldSheet.SetActive(false);
            else if (GameObject.Find("Content_Root") is GameObject contentRoot && contentRoot.GetComponentInParent<Canvas>() != null)
                contentRoot.GetComponentInParent<Canvas>().gameObject.SetActive(false);

            SimulationResultReport report = SimulationResultStore.TryLoad(out SimulationResultReport loaded) ? loaded : null;
            ResultReportWindow.Show(report);

            // 설정 창(2026-11-23): 시뮬레이션과 같은 창(Y·왼손 엄지·중지로 열기, 화면 모드, 창 배치).
            // 결과 씬에서는 종료 버튼이 '메인메뉴로'입니다.
            new GameObject("ResultSettings").AddComponent<WristMenu>().InitForResultScene();
        }
    }
}
