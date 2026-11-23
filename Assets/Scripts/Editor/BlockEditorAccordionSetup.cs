#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 새로 만들기 창 아코디언이 매끄럽게 펼쳐지도록 레이아웃만 정리한다.
/// - 창은 위쪽 기준으로 아래로만 늘어나게(머리말이 위로 밀리지 않게)
/// - '식당 이름' 줄과 '영업 시작!' 버튼을 간격 꼼수(spacing 200) 대신 정상 세로 배치로
/// - 펼치는 동안 내용이 밖으로 삐져나오지 않게 RectMask2D, 서서히 나타나게 CanvasGroup
/// 버튼 이벤트와 입력 필드 연결은 건드리지 않는다.
/// </summary>
internal static class BlockEditorAccordionSetup
{
    [MenuItem("Tools/Block Editor/새로 만들기 아코디언 정리 (MainMenu)")]
    private static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform container = GameObject.Find("Canvas")?.transform
            .Find("PF_Screen_MainMenuPanel (1)/PF_Screen_NewGamePanel (2)/AccordionContainer");
        if (scene.name != "MainMenu" || container == null)
        {
            Debug.LogWarning("[아코디언] MainMenu 씬의 AccordionContainer를 찾지 못했습니다.");
            return;
        }

        // 1) 화면 가운데 기준: 펼치면 위아래로 함께 늘어남 (2026-11-23, 예전엔 위쪽 기준 +215 라 창이 위로 치우침)
        RectTransform containerRect = (RectTransform)container;
        Undo.RecordObject(containerRect, "아코디언");
        containerRect.pivot = new Vector2(0.5f, 0.5f);
        containerRect.anchoredPosition = Vector2.zero;

        foreach (string name in new[] { "CustomFields", "PresetFields" })
        {
            Transform fields = container.Find(name);
            if (fields == null) continue;
            if (fields.GetComponent<RectMask2D>() == null) Undo.AddComponent<RectMask2D>(fields.gameObject);
            CanvasGroup group = fields.GetComponent<CanvasGroup>();
            if (group == null) group = Undo.AddComponent<CanvasGroup>(fields.gameObject);
            group.alpha = fields.gameObject.activeSelf ? 1f : 0f;
            // 안쪽 줄의 최소 높이 합이 접힘을 막지 않게 칸 자체 최소 높이는 0
            LayoutElement fieldsElement = fields.GetComponent<LayoutElement>();
            if (fieldsElement != null)
            {
                Undo.RecordObject(fieldsElement, "아코디언");
                fieldsElement.minHeight = 0f;
            }
        }

        // 2) 안쪽 세로 배치: [식당 이름 줄 44] - 16 - [영업 시작! 50]
        Transform custom = container.Find("CustomFields");
        if (custom != null)
        {
            VerticalLayoutGroup layout = custom.GetComponent<VerticalLayoutGroup>();
            Undo.RecordObject(layout, "아코디언");
            layout.padding = new RectOffset(20, 20, 20, 18);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Transform row = custom.Find("Field_RestaurantName");
            if (row != null)
            {
                SetPreferred(row, 44f);

                RectTransform label = row.Find("Name") as RectTransform;
                if (label != null)
                {
                    Undo.RecordObject(label, "아코디언");
                    label.anchorMin = new Vector2(0f, 0f);
                    label.anchorMax = new Vector2(0f, 1f);
                    label.pivot = new Vector2(0f, 0.5f);
                    label.sizeDelta = new Vector2(120f, 0f);
                    label.anchoredPosition = Vector2.zero;
                    TMP_Text labelText = label.GetComponent<TMP_Text>();
                    if (labelText != null)
                    {
                        Undo.RecordObject(labelText, "아코디언");
                        labelText.alignment = TextAlignmentOptions.MidlineLeft;
                        labelText.fontSize = 20f;
                    }
                }

                TMP_InputField input = row.GetComponentInChildren<TMP_InputField>(true);
                if (input != null)
                {
                    RectTransform inputRect = (RectTransform)input.transform;
                    Undo.RecordObject(inputRect, "아코디언");
                    inputRect.anchorMin = new Vector2(0f, 0f);
                    inputRect.anchorMax = new Vector2(1f, 1f);
                    inputRect.pivot = new Vector2(0.5f, 0.5f);
                    inputRect.offsetMin = new Vector2(130f, 0f);
                    inputRect.offsetMax = Vector2.zero;
                    foreach (TMP_Text text in new[] { input.textComponent, input.placeholder as TMP_Text })
                    {
                        if (text == null) continue;
                        Undo.RecordObject(text, "아코디언");
                        text.fontSize = 18f;
                        text.alignment = TextAlignmentOptions.MidlineLeft;
                    }
                    if (input.placeholder is TMP_Text placeholder)
                        placeholder.text = "시나리오명을 입력해 주세요";
                    input.pointSize = 18f;
                    EditorUtility.SetDirty(input);

                    RectTransform textArea = input.textViewport;
                    if (textArea != null)
                    {
                        Undo.RecordObject(textArea, "아코디언");
                        textArea.anchorMin = Vector2.zero;
                        textArea.anchorMax = Vector2.one;
                        textArea.offsetMin = new Vector2(12f, 4f);
                        textArea.offsetMax = new Vector2(-12f, -4f);
                        foreach (RectTransform child in textArea)
                        {
                            Undo.RecordObject(child, "아코디언");
                            child.anchorMin = Vector2.zero;
                            child.anchorMax = Vector2.one;
                            child.offsetMin = Vector2.zero;
                            child.offsetMax = Vector2.zero;
                        }
                    }
                }
            }

            Transform create = custom.Find("Button_Create");
            if (create != null) SetPreferred(create, 50f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[아코디언] 새로 만들기 창 레이아웃을 정리하고 씬을 저장했습니다.");
    }

    private static void SetPreferred(Transform target, float height)
    {
        LayoutElement element = target.GetComponent<LayoutElement>();
        if (element == null) element = Undo.AddComponent<LayoutElement>(target.gameObject);
        Undo.RecordObject(element, "아코디언");
        element.minHeight = height;
        element.preferredHeight = height;
        element.flexibleHeight = 0f;
        EditorUtility.SetDirty(element);
    }
}
#endif
