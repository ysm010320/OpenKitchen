using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace NodeSystem
{
    /// <summary>
    /// GuestArrival 전용 패널: 전체 인원, 생성 퍼센트, 팀 간격과 팀 크기 슬롯을 관리합니다.
    /// </summary>
    public class GuestArrivalBlock : MonoBehaviour
    {
        private int totalPopulation = 100;
        private float guestPercent = 30f;
        private float arrivalInterval = 8f;
        private readonly HashSet<int> selectedGroupSizes = new HashSet<int> { 3, 4 };

        private InputField populationInput;
        private Slider percentSlider;
        private Slider intervalSlider;
        private Text percentValueText;
        private Text intervalValueText;
        private Text resultText;
        private readonly Dictionary<int, Button> groupButtons = new Dictionary<int, Button>();

        public int TotalPopulation => totalPopulation;
        public float GuestPercent => guestPercent;
        public float ArrivalInterval => arrivalInterval;
        public int TotalGuestCount => Mathf.Max(0, Mathf.RoundToInt(totalPopulation * guestPercent / 100f));
        public int[] SelectedGroupSizes => selectedGroupSizes.OrderBy(value => value).ToArray();

        private void Awake()
        {
            BuildPanel();
            RefreshUI();
        }

        public void SyncValuesFromUI()
        {
            if (populationInput != null && int.TryParse(populationInput.text, out int population))
            {
                totalPopulation = Mathf.Max(0, population);
            }

            if (percentSlider != null)
            {
                guestPercent = percentSlider.value;
            }

            if (intervalSlider != null)
            {
                arrivalInterval = intervalSlider.value;
            }

            RefreshUI();
        }

        public void SetValues(int population, float percent, float interval, int[] groups)
        {
            totalPopulation = Mathf.Max(0, population);
            guestPercent = Mathf.Clamp(percent, 0f, 100f);
            arrivalInterval = Mathf.Clamp(interval, 1f, 30f);
            selectedGroupSizes.Clear();

            if (groups != null)
            {
                foreach (int size in groups)
                {
                    if (size >= 1 && size <= 6)
                    {
                        selectedGroupSizes.Add(size);
                    }
                }
            }

            if (selectedGroupSizes.Count == 0)
            {
                selectedGroupSizes.Add(3);
                selectedGroupSizes.Add(4);
            }

            RefreshUI();
        }

        private void BuildPanel()
        {
            if (transform.Find("GuestArrivalPanel") != null)
            {
                return;
            }

            RectTransform rootRect = GetComponent<RectTransform>();
            if (rootRect != null)
            {
                rootRect.sizeDelta = new Vector2(460f, 330f);
            }

            foreach (Transform child in transform)
            {
                if (
                    child.name != "Header" &&
                    child.name != "InputPin" &&
                    child.name != "OutputPin"
                )
                {
                    child.gameObject.SetActive(false);
                }
            }

            GameObject panelObject = CreateUIObject("GuestArrivalPanel", transform);
            RectTransform panel = panelObject.GetComponent<RectTransform>();
            panel.anchorMin = new Vector2(0.04f, 0.05f);
            panel.anchorMax = new Vector2(0.96f, 0.88f);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;
            Image panelImage = panelObject.AddComponent<Image>();
            panelImage.color = new Color(0.12f, 0.14f, 0.18f, 0.98f);

            CreateLabel(panel, "전체 손님", new Vector2(12f, -12f), new Vector2(120f, 36f));
            populationInput = CreateInput(panel, "100", new Vector2(135f, -12f), new Vector2(100f, 36f));
            populationInput.onEndEdit.AddListener(_ => SyncValuesFromUI());

            CreateLabel(panel, "생성 비율", new Vector2(12f, -62f), new Vector2(120f, 32f));
            percentSlider = CreateSlider(panel, new Vector2(135f, -62f), new Vector2(210f, 30f), 0f, 100f, 30f);
            percentValueText = CreateLabel(panel, "30%", new Vector2(350f, -62f), new Vector2(65f, 32f));
            percentSlider.onValueChanged.AddListener(value => { guestPercent = value; RefreshUI(); });

            resultText = CreateLabel(panel, "실제 생성: 30명", new Vector2(12f, -105f), new Vector2(400f, 34f));
            resultText.color = new Color(0.35f, 0.9f, 1f);

            CreateLabel(panel, "팀 크기 선택", new Vector2(12f, -147f), new Vector2(150f, 32f));
            for (int size = 1; size <= 6; size++)
            {
                int capturedSize = size;
                Button button = CreateButton(
                    panel,
                    size + "명",
                    new Vector2(12f + (size - 1) * 67f, -183f),
                    new Vector2(58f, 38f)
                );
                button.onClick.AddListener(() => ToggleGroupSize(capturedSize));
                button.onClick.AddListener(AudioManager.Instance.PlayButtonClick);
                groupButtons[size] = button;
            }

            CreateLabel(panel, "다음 팀 최대 간격", new Vector2(12f, -235f), new Vector2(170f, 32f));
            intervalSlider = CreateSlider(panel, new Vector2(185f, -235f), new Vector2(160f, 30f), 1f, 30f, 8f);
            intervalValueText = CreateLabel(panel, "8초", new Vector2(350f, -235f), new Vector2(65f, 32f));
            intervalSlider.onValueChanged.AddListener(value => { arrivalInterval = value; RefreshUI(); });
        }

        private void ToggleGroupSize(int size)
        {
            if (!selectedGroupSizes.Add(size))
            {
                if (selectedGroupSizes.Count > 1)
                {
                    selectedGroupSizes.Remove(size);
                }
            }

            RefreshUI();
        }

        private void RefreshUI()
        {
            if (populationInput != null)
            {
                populationInput.SetTextWithoutNotify(totalPopulation.ToString());
            }
            percentSlider?.SetValueWithoutNotify(guestPercent);
            intervalSlider?.SetValueWithoutNotify(arrivalInterval);

            if (percentValueText != null) percentValueText.text = $"{guestPercent:0}%";
            if (intervalValueText != null) intervalValueText.text = $"{arrivalInterval:0}초";
            if (resultText != null) resultText.text = $"실제 생성: {TotalGuestCount}명";

            foreach (KeyValuePair<int, Button> pair in groupButtons)
            {
                pair.Value.image.color = selectedGroupSizes.Contains(pair.Key)
                    ? new Color(0.2f, 0.75f, 1f)
                    : new Color(0.28f, 0.3f, 0.34f);
            }
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private static Text CreateLabel(RectTransform parent, string value, Vector2 position, Vector2 size)
        {
            GameObject obj = CreateUIObject("Label", parent);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Text text = obj.AddComponent<Text>();
            text.font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 24);
            text.fontSize = 20;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }

        private static InputField CreateInput(RectTransform parent, string value, Vector2 position, Vector2 size)
        {
            GameObject obj = CreateUIObject("PopulationInput", parent);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            obj.AddComponent<Image>().color = Color.white;
            Text text = CreateLabel(rect, value, Vector2.zero, size);
            text.color = Color.black;
            text.alignment = TextAnchor.MiddleCenter;
            InputField input = obj.AddComponent<InputField>();
            input.textComponent = text;
            input.contentType = InputField.ContentType.IntegerNumber;
            input.text = value;
            return input;
        }

        private static Slider CreateSlider(RectTransform parent, Vector2 position, Vector2 size, float min, float max, float value)
        {
            GameObject obj = CreateUIObject("Slider", parent);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image background = obj.AddComponent<Image>();
            background.color = new Color(0.3f, 0.32f, 0.36f);

            GameObject fillObj = CreateUIObject("Fill", rect);
            RectTransform fillRect = fillObj.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(5f, 8f);
            fillRect.offsetMax = new Vector2(-5f, -8f);
            Image fill = fillObj.AddComponent<Image>();
            fill.color = new Color(0.2f, 0.75f, 1f);

            GameObject handleObj = CreateUIObject("Handle", rect);
            RectTransform handleRect = handleObj.GetComponent<RectTransform>();
            handleRect.sizeDelta = new Vector2(22f, 34f);
            Image handle = handleObj.AddComponent<Image>();
            handle.color = Color.white;

            Slider slider = obj.AddComponent<Slider>();
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handle;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.value = value;
            return slider;
        }

        private static Button CreateButton(RectTransform parent, string label, Vector2 position, Vector2 size)
        {
            GameObject obj = CreateUIObject("GroupSlot_" + label, parent);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = obj.AddComponent<Image>();
            Button button = obj.AddComponent<Button>();
            button.targetGraphic = image;
            Text text = CreateLabel(rect, label, Vector2.zero, size);
            text.alignment = TextAnchor.MiddleCenter;
            return button;
        }
    }
}
