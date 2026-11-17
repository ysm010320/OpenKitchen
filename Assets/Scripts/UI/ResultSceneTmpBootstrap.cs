using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Simulation.UI
{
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
            SceneManager.sceneLoaded += (scene, mode) => BindResultSheet();
            BindResultSheet();
        }

        private static void BindResultSheet()
        {
            if (SceneManager.GetActiveScene().name != "ResultScene") return;

            AudioManager.Instance.PlayResultScene();
            ConfigureCanvasForVR();

            TMP_Text title = FindText("Title_Text");
            TMP_Text orders = FindText("Orders_Text");
            TMP_Text menus = FindText("Menus_Text");
            TMP_Text incidents = FindText("Incidents_Text");
            if (!SimulationResultStore.TryLoad(out SimulationResultReport report))
            {
                if (orders != null) orders.text = "시뮬레이션 결과 데이터가 없습니다.";
                return;
            }

            if (title != null)
            {
                string restaurant = string.IsNullOrWhiteSpace(report.restaurantName)
                    ? "결과 보고서"
                    : $"{report.restaurantName} 결과 보고서";
                title.text = string.IsNullOrWhiteSpace(report.location)
                    ? restaurant
                    : $"{restaurant}\n<size=55%>{report.location}</size>";
            }

            GameObject contentRootObj = GameObject.Find("Content_Root");
            if (contentRootObj == null || orders == null || menus == null || incidents == null)
                return;

            ResultSceneReportController controller =
                contentRootObj.GetComponent<ResultSceneReportController>();
            if (controller == null)
                controller = contentRootObj.AddComponent<ResultSceneReportController>();

            controller.Setup(report, contentRootObj.GetComponent<RectTransform>(),
                orders, menus, incidents);
        }

        private static TMP_Text FindText(string objectName)
        {
            GameObject target = GameObject.Find(objectName);
            return target != null ? target.GetComponent<TMP_Text>() : null;
        }

        /// <summary>
        /// Screen Space - Overlay 캔버스는 데스크톱 화면에만 그려지고 VR
        /// 헤드셋 안에는 절대 렌더링되지 않습니다. World Space로 바꿔서
        /// 카메라 앞에 붙여야 헤드셋을 쓴 상태에서도 보입니다.
        /// </summary>
        private static void ConfigureCanvasForVR()
        {
            GameObject canvasObj = GameObject.Find("Canvas");
            if (canvasObj == null) return;

            Canvas canvas = canvasObj.GetComponent<Canvas>();
            if (canvas == null) return;

            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                MoveCanvasToVrCamera(canvasObj, canvas);
            }

            // Meta Interaction SDK 레이·커서로 "다음 ▶"/"종료" 버튼을 누릅니다.
            // 머리를 따라 2m 앞에 붙어 있어 손가락이 닿지 않으므로 직접 누르기(poke)는 붙이지 않습니다.
            IsdkCanvasInput.Attach(canvas, enablePoke: false);
        }

        private static void MoveCanvasToVrCamera(GameObject canvasObj, Canvas canvas)
        {
            canvas.renderMode = RenderMode.WorldSpace;

            if (canvasObj.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                canvasObj.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);

            Camera vrCamera = Camera.main;
            if (vrCamera == null) return;

            canvasRect.SetParent(vrCamera.transform, false);
            canvasRect.localPosition = new Vector3(0f, 0f, 2f);
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one * 0.00135f;
        }
    }
}
