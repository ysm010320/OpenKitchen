using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Simulation.UI
{
    /// <summary>임시 결과 씬이 빈 화면으로 보이지 않도록 기본 결과지를 구성합니다.</summary>
    internal static class ResultSceneTmpBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateResultSheet()
        {
            if (SceneManager.GetActiveScene().name != "ResultScene_tmp") return;

            GameObject cameraObject = new GameObject("Result Camera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(116, 153, 183, 255);
            cameraObject.tag = "MainCamera";

            GameObject canvasObject = new GameObject(
                "Result Canvas",
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            GameObject sheetObject = new GameObject("Result Sheet", typeof(Image));
            sheetObject.transform.SetParent(canvasObject.transform, false);
            RectTransform sheet = sheetObject.GetComponent<RectTransform>();
            sheet.anchorMin = new Vector2(0.12f, 0.1f);
            sheet.anchorMax = new Vector2(0.88f, 0.9f);
            sheet.offsetMin = Vector2.zero;
            sheet.offsetMax = Vector2.zero;
            sheetObject.GetComponent<Image>().color = new Color32(239, 242, 249, 255);

            CreateText(sheet, "Title", "시뮬레이션 결과", 58f,
                new Vector2(0.1f, 0.78f), new Vector2(0.9f, 0.94f));
            CreateText(sheet, "Status", "모든 손님이 퇴장했습니다.\n결과 데이터 연결 준비 완료",
                34f, new Vector2(0.1f, 0.36f), new Vector2(0.9f, 0.68f));
        }

        private static void CreateText(
            RectTransform parent,
            string objectName,
            string value,
            float fontSize,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            GameObject textObject = new GameObject(objectName, typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color32(18, 43, 73, 255);
        }
    }
}
