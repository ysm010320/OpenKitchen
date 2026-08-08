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

            if (CreateCompressedBlockButtons(canvas.transform))
            {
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

        private bool CreateCompressedBlockButtons(Transform parent)
        {
            string[] oldButtons =
            {
                "ChooseFood_Button", "OrderFood_Button", "SetGender_Button",
                "WaitFood_Button", "WaitNextGuest_Button", "EatFood_Button",
                "PopulationGuest_Button", "FoodComplaint_Button",
                "SpawnGuest_Button", "MoveToTable_Button", "Sit_Button",
                "MakeFood_Button"
            };

            foreach (string oldName in oldButtons)
            {
                Transform oldButton = parent.Find(oldName);
                if (oldButton != null)
                {
                    oldButton.gameObject.SetActive(false);
                }
            }

            string[] types =
            {
                "GuestArrival", "SeatGuest", "GuestOrder", "CookFood",
                "ServeAndEat", "Wait", "ComplaintRule"
            };

            Color[] colors =
            {
                new Color(0.2f, 0.8f, 1f), Color.green, Color.yellow,
                Color.gray, Color.magenta, Color.cyan,
                new Color(1f, 0.45f, 0.15f)
            };

            for (int i = 0; i < types.Length; i++)
            {
                CreateSpawnButtonIfMissing(
                    parent,
                    types[i] + "_Button",
                    types[i],
                    new Vector2(280f + i * 135f, -20f),
                    colors[i]
                );
            }

            return true;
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
                Text existingText =
                    parent.Find(buttonName).GetComponentInChildren<Text>(true);
                if (existingText != null)
                {
                    existingText.text = GetKoreanBlockLabel(blockType);
                }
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

            text.text = GetKoreanBlockLabel(label);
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

        private static string GetKoreanBlockLabel(string blockType)
        {
            switch (blockType)
            {
                case "GuestArrival": return "손님 입장";
                case "SeatGuest": return "자동 착석";
                case "GuestOrder": return "메뉴 주문";
                case "CookFood": return "음식 조리";
                case "ServeAndEat": return "서빙·식사";
                case "Wait": return "기다리기";
                case "ComplaintRule": return "돌발상황";
                case "PopulationGuest": return "손님 비율";
                case "FoodComplaint": return "돌발상황";
                case "SpawnGuest": return "손님 생성";
                case "MoveToTable": return "테이블 이동";
                case "Sit": return "착석";
                case "ChooseFood": return "메뉴 선택";
                case "OrderFood": return "주문 받기";
                case "WaitFood": return "음식 대기";
                case "MakeFood": return "음식 만들기";
                case "EatFood": return "식사";
                default: return blockType;
            }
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
