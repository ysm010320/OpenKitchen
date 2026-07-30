using UnityEngine;
using UnityEngine.UI;

namespace NodeSystem
{
    /// <summary>
    /// NodeWorkspaceManager의 블록 생성 버튼과 실행 버튼을 관리합니다.
    /// </summary>
    public partial class NodeWorkspaceManager
    {
        /// <summary>
        /// 블록 에디터 위쪽에 필요한 블록 생성 버튼을 만듭니다.
        ///
        /// 같은 이름의 버튼이 이미 Canvas 바로 아래에 있으면
        /// 중복으로 생성하지 않습니다.
        /// </summary>
        private void CreateFoodButtons()
        {
            Canvas canvas =
                FindObjectOfType<Canvas>();

            if (canvas == null)
            {
                Debug.LogError(
                    "NodeWorkspaceManager: " +
                    "Canvas를 찾을 수 없어 " +
                    "블록 생성 버튼을 만들 수 없습니다."
                );
                return;
            }

            CreateSpawnButtonIfMissing(
                canvas.transform,
                "ChooseFood_Button",
                "ChooseFood",
                new Vector2(280f, -20f),
                Color.magenta
            );

            CreateSpawnButtonIfMissing(
                canvas.transform,
                "OrderFood_Button",
                "OrderFood",
                new Vector2(410f, -20f),
                Color.yellow
            );

            CreateSpawnButtonIfMissing(
                canvas.transform,
                "SetGender_Button",
                "SetGender",
                new Vector2(540f, -20f),
                new Color(0.8f, 0.4f, 0.8f)
            );

            CreateSpawnButtonIfMissing(
                canvas.transform,
                "WaitFood_Button",
                "WaitFood",
                new Vector2(670f, -20f),
                Color.gray
            );

            CreateSpawnButtonIfMissing(
                canvas.transform,
                "WaitNextGuest_Button",
                "WaitNextGuest",
                new Vector2(800f, -20f),
                Color.green
            );

            CreateSpawnButtonIfMissing(
                canvas.transform,
                "EatFood_Button",
                "EatFood",
                new Vector2(930f, -20f),
                Color.magenta
            );

            CreateSpawnButtonIfMissing(
                canvas.transform,
                "PopulationGuest_Button",
                "PopulationGuest",
                new Vector2(1060f, -20f),
                new Color(0.2f, 0.8f, 1f)
            );

            CreateSpawnButtonIfMissing(
                canvas.transform,
                "FoodComplaint_Button",
                "FoodComplaint",
                new Vector2(1190f, -20f),
                new Color(1f, 0.45f, 0.15f)
            );
        }

        /// <summary>
        /// 지정한 이름의 버튼이 없을 때만 새 블록 생성 버튼을 만듭니다.
        /// </summary>
        private void CreateSpawnButtonIfMissing(
            Transform parent,
            string buttonName,
            string blockType,
            Vector2 position,
            Color color
        )
        {
            if (
                parent.Find(buttonName) != null
            )
            {
                return;
            }

            CreateSpawnButton(
                parent,
                buttonName,
                blockType,
                position,
                color
            );
        }

        /// <summary>
        /// 전달받은 블록 타입을 생성하는 UI 버튼을 Canvas에 만듭니다.
        /// </summary>
        private void CreateSpawnButton(
            Transform parent,
            string buttonName,
            string label,
            Vector2 position,
            Color color
        )
        {
            GameObject buttonObject =
                new GameObject(
                    buttonName,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(Button)
                );

            buttonObject.transform.SetParent(
                parent,
                false
            );

            RectTransform buttonRect =
                buttonObject.GetComponent<RectTransform>();

            buttonRect.anchorMin =
                new Vector2(0f, 1f);
            buttonRect.anchorMax =
                new Vector2(0f, 1f);
            buttonRect.pivot =
                new Vector2(0f, 1f);
            buttonRect.anchoredPosition =
                position;
            buttonRect.sizeDelta =
                new Vector2(120f, 40f);

            Image buttonImage =
                buttonObject.GetComponent<Image>();

            buttonImage.color = color;

            Button button =
                buttonObject.GetComponent<Button>();

            GameObject textObject =
                new GameObject(
                    "Text",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Text)
                );

            textObject.transform.SetParent(
                buttonObject.transform,
                false
            );

            RectTransform textRect =
                textObject.GetComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text =
                textObject.GetComponent<Text>();

            text.text = label;
            text.font =
                Resources.GetBuiltinResource<Font>(
                    "LegacyRuntime.ttf"
                );
            text.color = Color.black;
            text.alignment =
                TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.raycastTarget = false;

            TestSpawner spawner =
                buttonObject.AddComponent<TestSpawner>();

            spawner.manager = this;
            spawner.targetBlockType = label;

            button.onClick.AddListener(
                spawner.SpawnRandomNode
            );
        }

        /// <summary>
        /// Canvas 오른쪽 위에 VR 시뮬레이션 실행 버튼을 만듭니다.
        /// RunButton이 이미 있으면 중복 생성하지 않습니다.
        /// </summary>
        private void CreateInGameRunButton()
        {
            Canvas canvas =
                FindObjectOfType<Canvas>();

            if (canvas == null)
            {
                return;
            }

            if (
                canvas.GetComponentInChildren<RunButton>(
                    true
                ) != null
            )
            {
                return;
            }

            GameObject buttonObject =
                new GameObject(
                    "RunSimulationButton_Auto",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(Button)
                );

            buttonObject.transform.SetParent(
                canvas.transform,
                false
            );

            RectTransform rect =
                buttonObject.GetComponent<RectTransform>();

            rect.anchorMin =
                new Vector2(1f, 1f);
            rect.anchorMax =
                new Vector2(1f, 1f);
            rect.pivot =
                new Vector2(1f, 1f);
            rect.anchoredPosition =
                new Vector2(-20f, -20f);
            rect.sizeDelta =
                new Vector2(160f, 60f);

            Image image =
                buttonObject.GetComponent<Image>();

            image.color =
                new Color(1f, 0.8f, 0.2f);

            Button button =
                buttonObject.GetComponent<Button>();

            RunButton runButton =
                buttonObject.AddComponent<RunButton>();

            runButton.targetSceneName =
                "VRSimulationScene";

            button.onClick.AddListener(
                runButton.ExecuteSimulation
            );

            GameObject textObject =
                new GameObject(
                    "Text",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Text)
                );

            textObject.transform.SetParent(
                buttonObject.transform,
                false
            );

            RectTransform textRect =
                textObject.GetComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text =
                textObject.GetComponent<Text>();

            text.text = "▶ RUN VR";
            text.font =
                Resources.GetBuiltinResource<Font>(
                    "LegacyRuntime.ttf"
                );
            text.color = Color.black;
            text.fontStyle = FontStyle.Bold;
            text.alignment =
                TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.raycastTarget = false;
        }
    }
}
