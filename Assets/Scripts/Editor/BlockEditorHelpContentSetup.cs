#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using S = BlockEditorSkinSetup;

/// <summary>
/// MainMenu의 사용법 창(HelpPanel)을 단계별로 넘겨 보는 설명서로 만든다.
/// 페이지마다 실제 화면 캡처(Assets/CaptoneUI/Help/help_N.png)와 설명을 보여주고,
/// 넘기기 동작은 런타임 HelpCarousel이 담당한다. 다시 실행하면 기존 설명서를 지우고 새로 만든다.
/// </summary>
internal static class BlockEditorHelpContentSetup
{
    private const string HelpImageFolder = "Assets/CaptoneUI/Help";

    private static readonly string[,] Steps =
    {
        { "시작하기",
          "메인 화면에서 '새로 만들기'를 누르고, '새 식당 만들기'를 펼쳐 시나리오명을 적은 뒤 '영업 시작!'을 눌러요. 새 식당은 기존 식당과 따로 저장돼요." },
        { "식당 위치",
          "왼쪽 패널 위쪽에서 시/도 · 시/군/구 · 읍/면/동을 차례로 고르면 그 지역 인구를 불러와 손님 수 계산에 써요." },
        { "메뉴 · 재료",
          "메뉴 이름과 가격을 적어요. 메뉴 옆 ≡ 버튼을 누르면 재료와 사용량(g), 그 메뉴의 원가율을 정할 수 있어요." },
        { "알림",
          "메뉴 옆 ≡ 버튼으로 연 창에서 알림을 확인해요. 메뉴 가격과 원가율 안내가 나와요." },
        { "기본 손님수",
          "기본·핵심고객층·직접선택은 평일·주말을, 매출기반은 요일을 골라요. 날씨도 함께 골라요." },
        { "시간대",
          "종일, 또는 아침·점심·저녁·심야 중에서 최대 3개까지 고를 수 있어요. 기본·핵심고객층·직접선택에서는 손님 수 배율로 쓰여요. 매출기반은 15분 단위 운영시간도 쓸 수 있고, 이 시간이 실제 체험 시간이 돼요. 손님이 일찍 다 나가도 시간이 끝날 때까지 진행해요. 시간대별 자동을 고르면 손님 많은 시간대에 더 몰려서 들어와요." },
        { "시뮬레이션",
          "5단계에서 '시뮬레이션 테스트'를 누르면 설정한 대로 VR 매장 운영이 시작돼요." },
        { "저장 · 이어서 진행",
          "위저드 왼쪽 아래 '적용'으로 지금 식당을 저장해요. 메인 화면의 '이어서 진행'을 누르면 마지막으로 실행한 시뮬레이션을 다시 실행해요." },
        { "불러오기 · 식당 관리",
          "'불러오기'에 만든 식당이 모두 보여요. 줄을 누르면 그 식당이 열리고, 왼쪽 ≡를 잡고 위아래로 끌면 순서가 바뀌어요. '삭제'를 누르면 확인 창이 뜨고, 한 번 더 '삭제'를 눌러야 지워져요." }
    };

    [MenuItem("Tools/Block Editor/사용법 설명서 만들기 (MainMenu)")]
    private static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform canvas = GameObject.Find("Canvas")?.transform;
        Transform help = canvas != null ? canvas.Find("HelpPanel") : null;
        Transform card = help != null ? help.Find("PanelBackground") : null;
        if (scene.name != "MainMenu" || card == null)
        {
            Debug.LogWarning("[사용법] MainMenu 씬의 HelpPanel/PanelBackground를 찾지 못했습니다.");
            return;
        }

        RenameCustomLabel(canvas);

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/CaptoneUI/Fonts/NotoSansKR-Regular SDF.asset");
        Sprite fill8 = S.EnsureSprite("round_fill_r8", 8, 0);
        Sprite ring8 = S.EnsureSprite("round_ring_r8_1", 8, 1);
        Sprite fill6 = S.EnsureSprite("round_fill_r6", 6, 0);
        Sprite ring6 = S.EnsureSprite("round_ring_r6_1", 6, 1);

        RectTransform cardRect = (RectTransform)card;
        Undo.RecordObject(cardRect, "사용법");
        cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(1120f, 640f);
        cardRect.anchoredPosition = new Vector2(cardRect.anchoredPosition.x, -20f);

        RectTransform title = (RectTransform)card.Find("Text_Title");
        if (title != null)
        {
            Undo.RecordObject(title, "사용법");
            title.anchorMin = title.anchorMax = new Vector2(0f, 1f);
            title.pivot = new Vector2(0f, 1f);
            title.sizeDelta = new Vector2(600f, 56f);
            title.anchoredPosition = new Vector2(40f, -26f);
            TMP_Text titleText = title.GetComponent<TMP_Text>();
            titleText.text = "사용 방법";
            titleText.fontSize = 34f;
            titleText.color = WizardSkin.Ink;
            titleText.fontStyle = FontStyles.Bold;
            titleText.alignment = TextAlignmentOptions.MidlineLeft;
            EditorUtility.SetDirty(titleText);
        }

        Transform placeholder = card.Find("Image_Help1");
        if (placeholder != null) placeholder.gameObject.SetActive(false);

        foreach (string old in new[] { "HelpSubtitle", "HelpContent", "HelpPages", "HelpNav",
                     "Button_Help_Close", "HelpDivider" })
        {
            Transform existing = card.Find(old);
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
        }
        HelpCarousel oldCarousel = card.GetComponent<HelpCarousel>();
        if (oldCarousel != null) Undo.DestroyObjectImmediate(oldCarousel);

        TMP_Text subtitle = NewText("HelpSubtitle", card, font,
            "화면을 클릭하거나 '다음'을 눌러 한 단계씩 넘겨 보세요.", 18f, WizardSkin.InkSub, FontStyles.Normal);
        Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(42f, -82f), new Vector2(900f, 30f));

        RectTransform divider = NewRect("HelpDivider", card);
        divider.anchorMin = new Vector2(0f, 1f);
        divider.anchorMax = new Vector2(1f, 1f);
        divider.offsetMin = new Vector2(40f, -124f);
        divider.offsetMax = new Vector2(-40f, -122f);
        divider.gameObject.AddComponent<Image>().color = WizardSkin.Ink;

        // ---------- 페이지 ----------
        RectTransform pagesRoot = NewRect("HelpPages", card);
        pagesRoot.anchorMin = Vector2.zero;
        pagesRoot.anchorMax = Vector2.one;
        pagesRoot.offsetMin = new Vector2(40f, 96f);
        pagesRoot.offsetMax = new Vector2(-40f, -142f);

        var pages = new List<GameObject>();
        for (int i = 0; i < Steps.GetLength(0); i++)
        {
            RectTransform page = NewRect($"Page_{i + 1}", pagesRoot);
            Stretch(page);

            // 왼쪽: 실제 화면 캡처(16:9). 누르면 다음 페이지.
            RectTransform shot = NewRect("Screenshot", page);
            shot.anchorMin = new Vector2(0f, 0.5f);
            shot.anchorMax = new Vector2(0f, 0.5f);
            shot.pivot = new Vector2(0f, 0.5f);
            shot.sizeDelta = new Vector2(704f, 396f);
            shot.anchoredPosition = Vector2.zero;
            Image shotImage = shot.gameObject.AddComponent<Image>();
            shotImage.sprite = LoadHelpSprite(i + 1);
            shotImage.color = shotImage.sprite != null ? Color.white : (Color)WizardSkin.SubSurface;
            shotImage.preserveAspect = true;
            Button shotButton = shot.gameObject.AddComponent<Button>();
            shotButton.targetGraphic = shotImage;
            S.Tint(shotButton);
            S.Border(shot, ring8, WizardSkin.Line);

            // 오른쪽: 단계 번호 + 제목 + 설명
            RectTransform info = NewRect("Info", page);
            info.anchorMin = new Vector2(0f, 0f);
            info.anchorMax = new Vector2(1f, 1f);
            info.offsetMin = new Vector2(732f, 0f);
            info.offsetMax = Vector2.zero;

            TMP_Text stepLabel = NewText("StepLabel", info, font, $"STEP {i + 1:00}", 16f,
                WizardSkin.Blue, FontStyles.Bold);
            stepLabel.characterSpacing = 8f;
            PlaceTop(stepLabel.rectTransform, 24f, 26f);

            TMP_Text stepTitle = NewText("Title", info, font, Steps[i, 0], 28f, WizardSkin.Ink, FontStyles.Bold);
            PlaceTop(stepTitle.rectTransform, 56f, 44f);

            TMP_Text body = NewText("Body", info, font, Steps[i, 1], 19f, WizardSkin.InkSub, FontStyles.Normal);
            body.rectTransform.anchorMin = new Vector2(0f, 0f);
            body.rectTransform.anchorMax = new Vector2(1f, 1f);
            body.rectTransform.offsetMin = new Vector2(0f, 40f);
            body.rectTransform.offsetMax = new Vector2(0f, -116f);
            body.alignment = TextAlignmentOptions.TopLeft;
            body.lineSpacing = 12f;
            body.enableAutoSizing = true;
            body.fontSizeMin = 14f;
            body.fontSizeMax = 19f;

            TMP_Text tip = NewText("Tip", info, font, "화면을 클릭하면 다음 설명으로 넘어가요.", 14f,
                WizardSkin.Mute, FontStyles.Normal);
            tip.rectTransform.anchorMin = new Vector2(0f, 0f);
            tip.rectTransform.anchorMax = new Vector2(1f, 0f);
            tip.rectTransform.pivot = new Vector2(0f, 0f);
            tip.rectTransform.offsetMin = new Vector2(0f, 6f);
            tip.rectTransform.offsetMax = new Vector2(0f, 30f);

            page.gameObject.SetActive(i == 0);
            pages.Add(page.gameObject);
        }

        // ---------- 아래 넘기기 막대 ----------
        RectTransform nav = NewRect("HelpNav", card);
        nav.anchorMin = new Vector2(0f, 0f);
        nav.anchorMax = new Vector2(1f, 0f);
        nav.pivot = new Vector2(0.5f, 0f);
        nav.offsetMin = new Vector2(40f, 26f);
        nav.offsetMax = new Vector2(-40f, 78f);

        Button prev = NavButton("Button_Prev", nav, font, "‹  이전", false, fill8, ring8, out _);
        RectTransform prevRect = (RectTransform)prev.transform;
        prevRect.anchorMin = prevRect.anchorMax = new Vector2(0f, 0.5f);
        prevRect.pivot = new Vector2(0f, 0.5f);
        prevRect.sizeDelta = new Vector2(170f, 50f);
        prevRect.anchoredPosition = Vector2.zero;

        Button next = NavButton("Button_Next", nav, font, "다음  ›", true, fill8, ring8, out TMP_Text nextLabel);
        RectTransform nextRect = (RectTransform)next.transform;
        nextRect.anchorMin = nextRect.anchorMax = new Vector2(1f, 0.5f);
        nextRect.pivot = new Vector2(1f, 0.5f);
        nextRect.sizeDelta = new Vector2(170f, 50f);
        nextRect.anchoredPosition = Vector2.zero;

        RectTransform dotsRoot = NewRect("Dots", nav);
        dotsRoot.anchorMin = dotsRoot.anchorMax = new Vector2(0.5f, 0.5f);
        dotsRoot.sizeDelta = new Vector2(240f, 12f);
        dotsRoot.anchoredPosition = new Vector2(0f, 10f);
        HorizontalLayoutGroup dotsLayout = dotsRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
        dotsLayout.spacing = 8f;
        dotsLayout.childAlignment = TextAnchor.MiddleCenter;
        dotsLayout.childControlWidth = false;
        dotsLayout.childControlHeight = false;
        var dots = new List<Image>();
        for (int i = 0; i < pages.Count; i++)
        {
            RectTransform dot = NewRect($"Dot_{i + 1}", dotsRoot);
            dot.sizeDelta = new Vector2(i == 0 ? 26f : 10f, 10f);
            Image dotImage = dot.gameObject.AddComponent<Image>();
            dotImage.sprite = EnsurePill();
            dotImage.type = Image.Type.Sliced;
            dotImage.color = i == 0 ? (Color)WizardSkin.Blue : WizardSkin.Line;
            dotImage.raycastTarget = false;
            dots.Add(dotImage);
        }

        TMP_Text pageLabel = NewText("PageLabel", nav, font, $"1 / {pages.Count}", 15f,
            WizardSkin.InkSub, FontStyles.Normal);
        pageLabel.alignment = TextAlignmentOptions.Center;
        RectTransform pageRect = pageLabel.rectTransform;
        pageRect.anchorMin = pageRect.anchorMax = new Vector2(0.5f, 0.5f);
        pageRect.sizeDelta = new Vector2(200f, 22f);
        pageRect.anchoredPosition = new Vector2(0f, -14f);

        // 닫기 버튼(오른쪽 위). 동작은 MainMenuManager가 연결한다.
        RectTransform close = NewRect("Button_Help_Close", card);
        close.anchorMin = close.anchorMax = new Vector2(1f, 1f);
        close.pivot = new Vector2(1f, 1f);
        close.sizeDelta = new Vector2(44f, 44f);
        close.anchoredPosition = new Vector2(-24f, -24f);
        close.gameObject.AddComponent<Image>();
        close.gameObject.AddComponent<Button>();
        S.Panel(close, fill6, WizardSkin.SubSurface);
        S.Border(close, ring6, WizardSkin.Line);
        S.Tint(close.GetComponent<Button>());
        TMP_Text x = NewText("Text", close, font, "×", 28f, WizardSkin.InkSub, FontStyles.Bold);
        x.alignment = TextAlignmentOptions.Center;
        Stretch(x.rectTransform);

        // 넘기기 동작 연결(직렬화 필드)
        HelpCarousel carousel = Undo.AddComponent<HelpCarousel>(card.gameObject);
        SerializedObject so = new SerializedObject(carousel);
        SetArray(so.FindProperty("pages"), pages.ConvertAll(p => (Object)p));
        so.FindProperty("previousButton").objectReferenceValue = prev;
        so.FindProperty("nextButton").objectReferenceValue = next;
        so.FindProperty("nextLabel").objectReferenceValue = nextLabel;
        so.FindProperty("pageLabel").objectReferenceValue = pageLabel;
        SetArray(so.FindProperty("dots"), dots.ConvertAll(d => (Object)d));
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[사용법] 단계별 설명서(캡처 6장)와 넘기기 버튼을 만들고 씬을 저장했습니다.");
    }

    /// <summary>새로 만들기 창의 'Custom' 머리말을 '새 식당 만들기'로 바꾼다.</summary>
    private static void RenameCustomLabel(Transform canvas)
    {
        foreach (TMP_Text label in canvas.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label.text.Trim() != "Custom") continue;
            Undo.RecordObject(label, "사용법");
            label.text = "새 식당 만들기";
            EditorUtility.SetDirty(label);
        }
    }

    private static Sprite LoadHelpSprite(int number)
    {
        string path = $"{HelpImageFolder}/help_{number}.png";
        if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
            importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite EnsurePill() => S.EnsureSprite("round_fill_r5", 5, 0);

    private static Button NavButton(string name, Transform parent, TMP_FontAsset font, string label,
        bool primary, Sprite fill, Sprite ring, out TMP_Text text)
    {
        RectTransform rect = NewRect(name, parent);
        rect.gameObject.AddComponent<Image>();
        Button button = rect.gameObject.AddComponent<Button>();
        S.Panel(rect, fill, primary ? WizardSkin.Blue : WizardSkin.Surface);
        if (!primary) S.Border(rect, ring, WizardSkin.Line);
        S.Tint(button);
        text = NewText("Text", rect, font, label, 19f, primary ? WizardSkin.Surface : WizardSkin.Ink,
            FontStyles.Bold);
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform);
        return button;
    }

    private static void SetArray(SerializedProperty property, List<Object> values)
    {
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        Undo.RegisterCreatedObjectUndo(go, "사용법");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font, string value,
        float size, Color color, FontStyles style)
    {
        RectTransform rect = NewRect(name, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private static void PlaceTop(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(0f, -top - height);
        rect.offsetMax = new Vector2(0f, -top);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
#endif
