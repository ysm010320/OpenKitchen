using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;

namespace NodeSystem
{
    /// <summary>
    /// BlockNode의 입력창 생성, 연결, 배치 및 입력값 조회 기능을 담당
    /// </summary>
    public partial class BlockNode
    {
        /// <summary>
        /// 기존 ParameterInput이 있으면 연결하고,
        /// 없으면 새로 생성
        /// </summary>
        private void ConnectOrCreateParameterInput()
        {
            Transform existingInput =
                transform.Find("ParameterInput");

            if (existingInput != null)
            {
                parameterInput =
                    existingInput.GetComponent<InputField>();
            }

            if (parameterInput == null)
            {
                CreateInputField();
            }
        }

        /// <summary>
        /// 프리팹에 이미 생성된 두 번째 입력창이 있다면 연결
        /// </summary>
        private void ConnectExistingSecondInput()
        {
            Transform existingSecondInput =
                transform.Find("ParameterInput2");

            if (existingSecondInput != null)
            {
                parameterInput2 =
                    existingSecondInput.GetComponent<InputField>();
            }
        }

        /// <summary>
        /// 블록에서 사용할 기본 입력창을 동적으로 생성
        /// </summary>
        private void CreateInputField()
        {
            GameObject inputObj =
                new GameObject("ParameterInput");

            inputObj.transform.SetParent(
                transform,
                false
            );

            RectTransform inputRect =
                inputObj.AddComponent<RectTransform>();

            SetSingleInputLayout(inputRect);

            Image backgroundImage =
                inputObj.AddComponent<Image>();

            backgroundImage.color = Color.white;

            GameObject textObj =
                new GameObject("Text");

            textObj.transform.SetParent(
                inputObj.transform,
                false
            );

            RectTransform textRect =
                textObj.AddComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(5f, 5f);
            textRect.offsetMax = new Vector2(-5f, -5f);

            Text inputText =
                textObj.AddComponent<Text>();

            inputText.font =
                Resources.GetBuiltinResource<Font>(
                    "LegacyRuntime.ttf"
                );

            inputText.fontSize = 20;
            inputText.color = Color.black;
            inputText.alignment =
                TextAnchor.MiddleCenter;

            parameterInput =
                inputObj.AddComponent<InputField>();

            parameterInput.textComponent = inputText;

            parameterInput.contentType =
                InputField.ContentType.Standard;

            parameterInput.text = "1";
        }

        /// <summary>
        /// 첫 번째 입력창을 입력창 하나만 사용하는 기본 크기로 복구
        /// </summary>
        private void RestoreSingleInputLayout()
        {
            if (parameterInput == null)
            {
                return;
            }

            RectTransform inputRect =
                parameterInput.GetComponent<RectTransform>();

            if (inputRect != null)
            {
                SetSingleInputLayout(inputRect);
            }
        }

        /// <summary>
        /// 전달받은 입력창 RectTransform을 단일 입력창용 위치와 크기로 설정
        /// </summary>
        /// <param name="inputRect">배치를 설정할 입력창의 RectTransform</param>
        private void SetSingleInputLayout(
            RectTransform inputRect
        )
        {
            inputRect.anchorMin =
                new Vector2(0.2f, 0.1f);

            inputRect.anchorMax =
                new Vector2(0.8f, 0.4f);

            inputRect.offsetMin = Vector2.zero;
            inputRect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// 첫 번째 입력창의 문자열을 정수로 변환해 반환
        /// 변환할 수 없거나 입력창이 없으면 기본값 1을 반환
        /// </summary>
        /// <returns>첫 번째 입력창의 정수 값</returns>
        public int GetParameterValue()
        {
            if (
                parameterInput != null &&
                int.TryParse(
                    parameterInput.text,
                    out int value
                )
            )
            {
                return value;
            }

            return 1;
        }

        /// <summary>
        /// 두 번째 입력창의 문자열을 정수로 변환해 반환
        /// 변환할 수 없거나 입력창이 없으면 기본값 0을 반환
        /// </summary>
        /// <returns>두 번째 입력창의 정수 값</returns>
        public int GetParameterValue2()
        {
            if (
                parameterInput2 != null &&
                int.TryParse(
                    parameterInput2.text,
                    out int value
                )
            )
            {
                return value;
            }

            return 0;
        }

        /// <summary>
        /// 첫 번째 입력창에 입력된 문자열을 그대로 반환
        /// 입력창이 없으면 빈 문자열을 반환
        /// </summary>
        /// <returns>첫 번째 입력창의 문자열 값</returns>
        public string GetParameterStringValue()
        {
            if (parameterInput != null)
            {
                return parameterInput.text;
            }

            return string.Empty;
        }

        public string GetParameterStringValue2()
        {
            return parameterInput2 != null
                ? parameterInput2.text
                : string.Empty;
        }

        public string[] GetMenuOptions()
        {
            List<string> options = new List<string>();

            foreach (Dropdown dropdown in menuSlotDropdowns)
            {
                if (dropdown == null || !dropdown.gameObject.activeSelf ||
                    dropdown.options.Count == 0)
                {
                    continue;
                }

                string value = dropdown.options[dropdown.value].text.Trim();
                if (!string.IsNullOrEmpty(value))
                {
                    options.Add(value);
                }
            }

            return options.ToArray();
        }

        public void SetMenuOptions(string[] options)
        {
            ConfigureMenuSlotInputs();

            string[] normalized = options == null
                ? new string[0]
                : options.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();

            if (normalized.Length > 0)
            {
                foreach (Dropdown dropdown in menuSlotDropdowns)
                {
                    dropdown.options.Clear();
                    foreach (string option in normalized)
                        dropdown.options.Add(new Dropdown.OptionData(option));
                }
            }

            for (int i = 0; i < menuSlotDropdowns.Count; i++)
            {
                Dropdown dropdown = menuSlotDropdowns[i];
                bool visible = normalized.Length == 0 ||
                    i < Mathf.Min(5, normalized.Length);
                dropdown.gameObject.SetActive(visible);
                if (!visible) continue;

                string wanted = options != null && i < options.Length
                    ? options[i]
                    : dropdown.options[i % dropdown.options.Count].text;

                int selected = dropdown.options.FindIndex(
                    option => option.text == wanted ||
                        option.text.StartsWith(wanted.Split(':')[0] + ":")
                );
                dropdown.value = selected >= 0 ? selected : 0;
                dropdown.RefreshShownValue();
            }

            ResizeGuestOrderBlock(normalized.Length == 0
                ? menuSlotDropdowns.Count
                : Mathf.Min(5, normalized.Length));
        }

        private void ResizeGuestOrderBlock(int visibleMenuCount)
        {
            int count = Mathf.Clamp(visibleMenuCount, 1, 5);
            const float slotWidth = 92f;
            const float slotGap = 10f;
            const float sidePadding = 16f;
            float contentWidth = count * slotWidth + (count - 1) * slotGap;
            float blockWidth = Mathf.Max(240f, contentWidth + sidePadding * 2f);

            if (rectTransform != null)
            {
                rectTransform.sizeDelta = new Vector2(
                    blockWidth,
                    rectTransform.sizeDelta.y
                );
            }

            float firstX = (blockWidth - contentWidth) * 0.5f;
            for (int i = 0; i < menuSlotDropdowns.Count; i++)
            {
                Dropdown dropdown = menuSlotDropdowns[i];
                if (dropdown == null) continue;

                RectTransform dropdownRect =
                    dropdown.GetComponent<RectTransform>();
                if (dropdownRect == null) continue;

                dropdownRect.anchorMin = new Vector2(0f, 0.08f);
                dropdownRect.anchorMax = new Vector2(0f, 0.38f);
                dropdownRect.pivot = new Vector2(0f, 0.5f);
                dropdownRect.sizeDelta = new Vector2(slotWidth, 0f);
                dropdownRect.anchoredPosition = new Vector2(
                    firstX + i * (slotWidth + slotGap),
                    0f
                );
            }
        }

        private void ConfigureMenuSlotInputs()
        {
            HideParameterInputs();

            foreach (InputField oldInput in menuSlotInputs)
            {
                if (oldInput != null)
                {
                    oldInput.gameObject.SetActive(false);
                }
            }

            if (rectTransform != null)
            {
                rectTransform.sizeDelta = new Vector2(520f, 150f);
            }

            if (menuSlotDropdowns.Count == 0)
            {
                string[] defaults =
                {
                    "버거:8", "소고기:14", "치킨:12", "생선:10", "문어:16"
                };

                // 메뉴 카탈로그가 있으면 그 메뉴를 기본 목록으로 씁니다. (슬롯은 5개)
                if (Simulation.FoodMenuRegistry.HasCatalog)
                {
                    string[] catalogDefaults = Simulation.FoodMenuRegistry.DefaultMenuOptions(5);
                    if (catalogDefaults.Length > 0)
                    {
                        defaults = new string[5];
                        for (int i = 0; i < defaults.Length; i++)
                            defaults[i] = catalogDefaults[i % catalogDefaults.Length];
                    }
                }

                string[] savedMenus =
                    BlockEditorRestaurantProfile.GetSavedSimulationMenuOptions();
                string[] initialMenus = savedMenus != null && savedMenus.Length > 0
                    ? savedMenus.Take(5).ToArray()
                    : defaults;

                for (int i = 0; i < defaults.Length; i++)
                {
                    menuSlotDropdowns.Add(CreateMenuSlotDropdown(
                        i,
                        initialMenus,
                        i % initialMenus.Length
                    ));
                }
            }

            string[] currentSavedMenus =
                BlockEditorRestaurantProfile.GetSavedSimulationMenuOptions();
            int initialVisibleCount = currentSavedMenus != null &&
                currentSavedMenus.Length > 0
                ? Mathf.Min(5, currentSavedMenus.Length)
                : menuSlotDropdowns.Count;

            for (int i = 0; i < menuSlotDropdowns.Count; i++)
            {
                Dropdown dropdown = menuSlotDropdowns[i];
                if (dropdown != null)
                {
                    dropdown.gameObject.SetActive(i < initialVisibleCount);
                }
            }

            ResizeGuestOrderBlock(initialVisibleCount);
        }

        private Dropdown CreateMenuSlotDropdown(
            int index,
            string[] menuOptions,
            int defaultIndex
        )
        {
            Font font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 24);
            GameObject root = new GameObject($"MenuDropdown_{index}");
            root.transform.SetParent(transform, false);
            RectTransform rootRect = root.AddComponent<RectTransform>();
            float start = 0.025f + index * 0.195f;
            rootRect.anchorMin = new Vector2(start, 0.08f);
            rootRect.anchorMax = new Vector2(start + 0.18f, 0.38f);
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            Image background = root.AddComponent<Image>();
            background.color = new Color(0.9608f, 0.9608f, 0.9608f, 1f);

            GameObject captionObject = new GameObject("Label");
            captionObject.transform.SetParent(root.transform, false);
            RectTransform captionRect = captionObject.AddComponent<RectTransform>();
            captionRect.anchorMin = Vector2.zero;
            captionRect.anchorMax = Vector2.one;
            captionRect.offsetMin = new Vector2(5f, 2f);
            captionRect.offsetMax = new Vector2(-20f, -2f);
            Text caption = captionObject.AddComponent<Text>();
            caption.font = font;
            caption.fontSize = 14;
            caption.color = Color.black;
            caption.alignment = TextAnchor.MiddleLeft;
            caption.raycastTarget = false;

            GameObject arrowObject = new GameObject("Arrow");
            arrowObject.transform.SetParent(root.transform, false);
            RectTransform arrowRect = arrowObject.AddComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(1f, 0.5f);
            arrowRect.anchorMax = new Vector2(1f, 0.5f);
            arrowRect.sizeDelta = new Vector2(18f, 18f);
            arrowRect.anchoredPosition = new Vector2(-10f, 0f);
            Text arrow = arrowObject.AddComponent<Text>();
            arrow.font = font;
            arrow.text = "▼";
            arrow.fontSize = 13;
            arrow.color = Color.gray;
            arrow.alignment = TextAnchor.MiddleCenter;
            arrow.raycastTarget = false;

            GameObject templateObject = new GameObject("Template");
            templateObject.transform.SetParent(root.transform, false);
            RectTransform templateRect = templateObject.AddComponent<RectTransform>();
            templateRect.anchorMin = new Vector2(0f, 0f);
            templateRect.anchorMax = new Vector2(1f, 0f);
            templateRect.pivot = new Vector2(0.5f, 1f);
            templateRect.anchoredPosition = Vector2.zero;
            templateRect.sizeDelta = new Vector2(0f, 150f);
            Image templateImage = templateObject.AddComponent<Image>();
            templateImage.color = Color.white;
            ScrollRect scrollRect = templateObject.AddComponent<ScrollRect>();

            GameObject viewportObject = new GameObject("Viewport");
            viewportObject.transform.SetParent(templateObject.transform, false);
            RectTransform viewportRect = viewportObject.AddComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            viewportObject.AddComponent<Image>().color = Color.white;
            viewportObject.AddComponent<Mask>().showMaskGraphic = false;

            GameObject contentObject = new GameObject("Content");
            contentObject.transform.SetParent(viewportObject.transform, false);
            RectTransform contentRect = contentObject.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = new Vector2(0f, 30f);

            GameObject itemObject = new GameObject("Item");
            itemObject.transform.SetParent(contentObject.transform, false);
            RectTransform itemRect = itemObject.AddComponent<RectTransform>();
            itemRect.anchorMin = new Vector2(0f, 0.5f);
            itemRect.anchorMax = new Vector2(1f, 0.5f);
            itemRect.sizeDelta = new Vector2(0f, 30f);
            Image itemBackground = itemObject.AddComponent<Image>();
            itemBackground.color = new Color(0.93f, 0.93f, 0.93f, 1f);
            Toggle itemToggle = itemObject.AddComponent<Toggle>();
            itemToggle.targetGraphic = itemBackground;

            GameObject itemLabelObject = new GameObject("Item Label");
            itemLabelObject.transform.SetParent(itemObject.transform, false);
            RectTransform itemLabelRect = itemLabelObject.AddComponent<RectTransform>();
            itemLabelRect.anchorMin = Vector2.zero;
            itemLabelRect.anchorMax = Vector2.one;
            itemLabelRect.offsetMin = new Vector2(6f, 0f);
            itemLabelRect.offsetMax = new Vector2(-4f, 0f);
            Text itemLabel = itemLabelObject.AddComponent<Text>();
            itemLabel.font = font;
            itemLabel.fontSize = 14;
            itemLabel.color = Color.black;
            itemLabel.alignment = TextAnchor.MiddleLeft;
            itemLabel.raycastTarget = false;

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;
            scrollRect.horizontal = false;
            templateObject.SetActive(false);

            Dropdown dropdown = root.AddComponent<Dropdown>();
            dropdown.targetGraphic = background;
            dropdown.template = templateRect;
            dropdown.captionText = caption;
            dropdown.itemText = itemLabel;
            dropdown.options.Clear();
            foreach (string option in menuOptions)
            {
                dropdown.options.Add(new Dropdown.OptionData(option));
            }
            dropdown.value = Mathf.Clamp(defaultIndex, 0, menuOptions.Length - 1);
            dropdown.RefreshShownValue();
            return dropdown;
        }

        private InputField CreateMenuSlotInput(int index, string defaultValue)
        {
            GameObject inputObject = new GameObject($"MenuSlot_{index}");
            inputObject.transform.SetParent(transform, false);

            RectTransform rect = inputObject.AddComponent<RectTransform>();
            float width = 0.17f;
            float start = 0.035f + index * 0.19f;
            rect.anchorMin = new Vector2(start, 0.08f);
            rect.anchorMax = new Vector2(start + width, 0.38f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image image = inputObject.AddComponent<Image>();
            image.color = new Color(1f, 0.98f, 0.82f);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(inputObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(3f, 3f);
            textRect.offsetMax = new Vector2(-3f, -3f);

            Text text = textObject.AddComponent<Text>();
            text.font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 24);
            text.fontSize = 16;
            text.color = Color.black;
            text.alignment = TextAnchor.MiddleCenter;

            InputField input = inputObject.AddComponent<InputField>();
            input.textComponent = text;
            input.contentType = InputField.ContentType.Standard;
            input.text = defaultValue;
            return input;
        }

        /// <summary>
        /// 첫 번째 입력창의 활성화 상태, 입력 형식 및 기본값을 설정
        /// </summary>
        /// <param name="defaultValue">입력창에 표시할 기본값</param>
        /// <param name="contentType">InputField에 적용할 입력 형식</param>
        private void SetPrimaryInput(
            string defaultValue,
            InputField.ContentType contentType
        )
        {
            if (parameterInput == null)
            {
                return;
            }

            parameterInput.gameObject.SetActive(true);
            parameterInput.contentType = contentType;
            parameterInput.text = defaultValue;
        }

        /// <summary>
        /// SetGender 블록에서 사용할 두 번째 입력창을 동적으로 생성
        /// 이미 생성되어 있다면 다시 활성화
        /// </summary>
        private void CreateSecondInputField()
        {
            if (parameterInput2 != null)
            {
                parameterInput2.gameObject.SetActive(true);
                return;
            }

            GameObject inputObj =
                new GameObject("ParameterInput2");

            inputObj.transform.SetParent(
                transform,
                false
            );

            RectTransform inputRect =
                inputObj.AddComponent<RectTransform>();

            inputRect.anchorMin =
                new Vector2(0.55f, 0.1f);

            inputRect.anchorMax =
                new Vector2(0.9f, 0.4f);

            inputRect.offsetMin = Vector2.zero;
            inputRect.offsetMax = Vector2.zero;

            Image backgroundImage =
                inputObj.AddComponent<Image>();

            backgroundImage.color = Color.white;

            GameObject textObj =
                new GameObject("Text");

            textObj.transform.SetParent(
                inputObj.transform,
                false
            );

            RectTransform textRect =
                textObj.AddComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(5f, 5f);
            textRect.offsetMax = new Vector2(-5f, -5f);

            Text inputText =
                textObj.AddComponent<Text>();

            inputText.font =
                Resources.GetBuiltinResource<Font>(
                    "LegacyRuntime.ttf"
                );

            inputText.fontSize = 20;
            inputText.color = Color.black;
            inputText.alignment =
                TextAnchor.MiddleCenter;

            parameterInput2 =
                inputObj.AddComponent<InputField>();

            parameterInput2.textComponent = inputText;

            parameterInput2.contentType =
                InputField.ContentType.IntegerNumber;

            parameterInput2.text = "1";
        }

        /// <summary>
        /// 포인터가 Slider, InputField, Scrollbar 또는 Dropdown 위에서 시작되었는지 확인
        /// 해당 UI 조작은 블록 이동으로 처리하지 않기 위해 사용
        /// </summary>
        /// <param name="eventData">현재 포인터 이벤트 정보</param>
        /// <returns>상호작용 가능한 UI 위라면 true, 아니면 false</returns>
        private bool IsPointerOverInteractiveControl(
            PointerEventData eventData
        )
        {
            GameObject pressedObject = null;

            if (
                eventData.pointerPressRaycast.gameObject != null
            )
            {
                pressedObject =
                    eventData.pointerPressRaycast.gameObject;
            }
            else if (
                eventData.pointerCurrentRaycast.gameObject != null
            )
            {
                pressedObject =
                    eventData.pointerCurrentRaycast.gameObject;
            }

            if (pressedObject == null)
            {
                return false;
            }

            if (
                pressedObject.GetComponentInParent<Slider>() != null
            )
            {
                return true;
            }

            if (
                pressedObject.GetComponentInParent<InputField>() != null
            )
            {
                return true;
            }

            if (
                pressedObject.GetComponentInParent<Scrollbar>() != null
            )
            {
                return true;
            }

            if (
                pressedObject.GetComponentInParent<Dropdown>() != null
            )
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// 드래그가 Slider 또는 InputField에서 시작되었는지 확인
        /// 해당 UI를 조작하는 동안 블록 전체가 이동하지 않도록 함
        /// </summary>
        /// <param name="eventData">현재 포인터 이벤트 정보</param>
        /// <returns>Slider 또는 InputField 위라면 true, 아니면 false</returns>
        private bool IsInteractiveUI(
            PointerEventData eventData
        )
        {
            GameObject targetObject =
                eventData.pointerPressRaycast.gameObject;

            if (targetObject == null)
            {
                targetObject =
                    eventData.pointerCurrentRaycast.gameObject;
            }

            if (targetObject == null)
            {
                return false;
            }

            Slider slider =
                targetObject.GetComponentInParent<Slider>();

            if (slider != null)
            {
                return true;
            }

            InputField inputField =
                targetObject.GetComponentInParent<InputField>();

            if (inputField != null)
            {
                return true;
            }

            return false;
        }
    }
}
