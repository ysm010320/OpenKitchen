using UnityEngine;
using UnityEngine.UI;

namespace NodeSystem
{
    /// <summary>
    /// NodeWorkspaceManager의 블록 생성 버튼과 실행 버튼을 관리합니다.
    /// </summary>
    public partial class NodeWorkspaceManager
    {
        /// <summary>임의의 Canvas가 아니라 현재 작업공간이 실제로 속한 Canvas를 사용했음.</summary>
        private Canvas GetBlockEditorCanvas()
        {
            Canvas ownCanvas = GetComponentInParent<Canvas>(true);
            return ownCanvas != null ? ownCanvas : FindObjectOfType<Canvas>();
        }

        /// <summary>
        /// 블록 에디터 위쪽에 필요한 블록 생성 버튼을 만듭니다.
        ///
        /// 같은 이름의 버튼이 이미 Canvas 바로 아래에 있으면
        /// 중복으로 생성하지 않습니다.
        /// </summary>
        private void CreateFoodButtons()
        {
            Canvas canvas = GetBlockEditorCanvas();

            if (canvas == null)
            {
                Debug.LogError(
                    "NodeWorkspaceManager: " +
                    "Canvas를 찾을 수 없어 " +
                    "블록 생성 버튼을 만들 수 없습니다."
                );
                return;
            }

            // 작업공간 패널 밖에 잘못 생성된 중복 버튼은 끄고, 패널 안의 고정 버튼만 사용했음.
            foreach (TestSpawner spawner in FindObjectsByType<TestSpawner>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (spawner != null && !spawner.transform.IsChildOf(transform))
                {
                    spawner.gameObject.SetActive(false);
                }
            }

            if (CreateCompressedBlockButtons(transform))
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
                "PopulationGuestButton",
                "SpawnGuest_Button", "MoveToTable_Button", "Sit_Button",
                "MakeFood_Button"
            };

            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (System.Array.IndexOf(oldButtons, child.name) >= 0)
                {
                    child.gameObject.SetActive(false);
                }
            }

            string[] types =
            {
                "GuestArrival", "SeatGuest", "GuestOrder", "CookFood",
                "ServeAndEat", "Wait", "ComplaintRule"
            };

            foreach (TestSpawner oldSpawner in parent.GetComponentsInChildren<TestSpawner>(true))
            {
                if (oldSpawner != null &&
                    System.Array.IndexOf(types, oldSpawner.targetBlockType) < 0)
                {
                    oldSpawner.gameObject.SetActive(false);
                }
            }

            Color[] colors =
            {
                new Color(0.30f, 0.48f, 0.63f),
                new Color(0.31f, 0.55f, 0.48f),
                new Color(0.68f, 0.53f, 0.27f),
                new Color(0.41f, 0.42f, 0.49f),
                new Color(0.61f, 0.40f, 0.55f),
                new Color(0.28f, 0.55f, 0.57f),
                new Color(0.68f, 0.38f, 0.30f)
            };

            for (int i = 0; i < types.Length; i++)
            {
                CreateSpawnButtonIfMissing(
                    parent,
                    types[i] + "_Button",
                    types[i],
                    new Vector2(280f + i * 140f, -20f),
                    colors[i]
                );

                // 같은 Canvas에 같은 종류의 버튼이 여러 개 저장된 경우 하나만 남겼음.
                Transform canonicalButton = parent.Find(types[i] + "_Button");
                foreach (TestSpawner duplicate in parent.GetComponentsInChildren<TestSpawner>(true))
                {
                    if (duplicate != null &&
                        duplicate.targetBlockType == types[i] &&
                        (canonicalButton == null || duplicate.transform != canonicalButton))
                    {
                        duplicate.gameObject.SetActive(false);
                    }
                }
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
                Transform existingButton = parent.Find(buttonName);
                Text existingText = existingButton.GetComponentInChildren<Text>(true);
                if (existingText != null)
                {
                    existingText.text = GetKoreanBlockLabel(blockType);
                    existingText.fontSize = 14;
                    existingText.fontStyle = FontStyle.Bold;
                    existingText.color = Color.white;
                }

                RectTransform existingRect = existingButton.GetComponent<RectTransform>();
                if (existingRect != null)
                {
                    existingRect.anchoredPosition = position;
                    existingRect.sizeDelta = new Vector2(130f, 42f);
                }

                Image existingImage = existingButton.GetComponent<Image>();
                if (existingImage != null)
                {
                    existingImage.color = color;
                    existingImage.raycastTarget = true;
                }
                existingButton.gameObject.SetActive(true);
                existingButton.SetAsLastSibling();

                TestSpawner spawner = existingButton.GetComponent<TestSpawner>();
                if (spawner == null) spawner = existingButton.gameObject.AddComponent<TestSpawner>();
                spawner.manager = this;
                spawner.targetBlockType = blockType;

                Button unityButton = existingButton.GetComponent<Button>();
                if (unityButton != null && Application.isPlaying)
                {
                    unityButton.onClick.RemoveListener(spawner.SpawnRandomNode);
                    unityButton.onClick.AddListener(spawner.SpawnRandomNode);
                    unityButton.interactable = true;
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
            buttonObject.transform.SetAsLastSibling();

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
                new Vector2(130f, 42f);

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
            text.color = Color.white;
            text.fontSize = 14;
            text.fontStyle = FontStyle.Bold;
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
            // UTF-8 한글 이름을 먼저 반환해 기존 파일에 남은 깨진 문자열을 화면에 사용하지 않게 했음.
            switch (blockType)
            {
                case "GuestArrival": return "손님 입장";
                case "SeatGuest": return "자동 착석";
                case "GuestOrder": return "메뉴 주문";
                case "CookFood": return "음식 조리";
                case "ServeAndEat": return "서빙·식사";
                case "Wait": return "기다리기";
                case "ComplaintRule": return "돌발상황";
            }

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
                GetBlockEditorCanvas();

            if (canvas == null)
            {
                return;
            }

            RunButton existingRunButton =
                transform.GetComponentInChildren<RunButton>(true);

            if (existingRunButton != null)
            {
                existingRunButton.targetSceneName = "VRSimulationScene";

                // 에디터에 고정 저장된 버튼은 플레이 시작 시 클릭 동작을 다시 연결했음.
                if (Application.isPlaying)
                {
                    Button existingButton = existingRunButton.GetComponent<Button>();
                    if (existingButton != null)
                    {
                        existingButton.onClick.RemoveListener(
                            existingRunButton.ExecuteSimulation
                        );
                        existingButton.onClick.AddListener(
                            existingRunButton.ExecuteSimulation
                        );
                        existingButton.interactable = true;
                    }
                }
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
                transform,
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
                new Color(1f, 0.9569f, 0.8392f);

            Button button =
                buttonObject.GetComponent<Button>();

            RunButton runButton =
                buttonObject.AddComponent<RunButton>();

            runButton.targetSceneName =
                "VRSimulationScene";

            if (Application.isPlaying)
            {
                button.onClick.AddListener(
                    runButton.ExecuteSimulation
                );
            }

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

        /// <summary>블록을 끌어다 놓아 삭제하는 휴지통 영역을 만들었음.</summary>
        private void CreateTrashZone()
        {
            Canvas canvas = GetBlockEditorCanvas();
            if (canvas == null) return;

            Transform existing = transform.Find("BlockTrashZone");
            GameObject trashObject;
            if (existing != null)
            {
                trashObject = existing.gameObject;
            }
            else
            {
                trashObject = new GameObject(
                    "BlockTrashZone", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                trashObject.transform.SetParent(transform, false);
            }

            trashZoneRect = trashObject.GetComponent<RectTransform>();
            trashZoneRect.anchorMin = new Vector2(1f, 0f);
            trashZoneRect.anchorMax = new Vector2(1f, 0f);
            trashZoneRect.pivot = new Vector2(1f, 0f);
            // 오른쪽 아래 저장 버튼과 겹치지 않도록 그 위에 배치했음.
            trashZoneRect.anchoredPosition = new Vector2(-24f, 112f);
            trashZoneRect.sizeDelta = new Vector2(180f, 72f);

            Image image = trashObject.GetComponent<Image>();
            image.color = new Color(0.45f, 0.20f, 0.22f, 0.96f);
            image.raycastTarget = false;

            Transform labelTransform = trashObject.transform.Find("Label");
            Text label;
            if (labelTransform == null)
            {
                GameObject labelObject = new GameObject(
                    "Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                labelObject.transform.SetParent(trashObject.transform, false);
                label = labelObject.GetComponent<Text>();
            }
            else label = labelTransform.GetComponent<Text>();

            RectTransform labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            label.text = "블록 휴지통";
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 20;
            label.fontStyle = FontStyle.Bold;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            trashObject.SetActive(true);
        }
    }
}
