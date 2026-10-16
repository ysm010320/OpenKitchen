#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 블록 에디터 위저드 씬의 왼쪽 설정 패널/재료 패널에 설문지 스킨(흰 카드 + 파란 포인트)을 입힌다.
/// 스프라이트·색·글자 크기만 바꾸며 위치, 계층, 버튼 이벤트, 입력 필드 연결은 건드리지 않는다.
/// </summary>
internal static class BlockEditorSkinSetup
{
    private const string SkinFolder = "Assets/CaptoneUI/Skin";

    [MenuItem("Tools/Block Editor/설문지 스킨 적용 (왼쪽 패널)")]
    private static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "BlockEditorWizard")
        {
            Debug.LogWarning("[스킨] BlockEditorWizard 씬을 연 상태에서 실행해 주세요.");
            return;
        }

        Sprite fill12 = EnsureSprite("round_fill_r12", 12, 0);
        Sprite fill8 = EnsureSprite("round_fill_r8", 8, 0);
        Sprite fill6 = EnsureSprite("round_fill_r6", 6, 0);
        Sprite ring12 = EnsureSprite("round_ring_r12_1", 12, 1);
        Sprite ring8 = EnsureSprite("round_ring_r8_1", 8, 1);
        Sprite ring6 = EnsureSprite("round_ring_r6_1", 6, 1);
        Sprite ring6Bold = EnsureSprite("round_ring_r6_2", 6, 2);

        Transform canvas = GameObject.Find("NodeCanvas")?.transform;
        if (canvas == null)
        {
            Debug.LogError("[스킨] NodeCanvas를 찾지 못했습니다.");
            return;
        }

        int count = 0;
        Transform left = canvas.Find("Left_Panel");
        if (left != null)
        {
            Panel(left, fill12, WizardSkin.Surface); Border(left, ring12, WizardSkin.Line); count++;

            Transform name = left.Find("RestaurantName_InputField");
            if (name != null)
            {
                Transform rail = name.Find("SignRail");
                if (rail != null) Undo.DestroyObjectImmediate(rail.gameObject);
                Panel(name, fill8, WizardSkin.Field);
                Border(name, EnsureSprite("round_ring_r8_2", 8, 2), WizardSkin.Blue);
                TMP_InputField nameInput = name.GetComponent<TMP_InputField>();
                InputColors(nameInput, 24f);
                if (nameInput != null)
                {
                    if (nameInput.textComponent != null)
                    {
                        nameInput.textComponent.characterSpacing = 0f;
                        EditorUtility.SetDirty(nameInput.textComponent);
                    }
                    if (nameInput.placeholder is TMP_Text namePlaceholder)
                    {
                        namePlaceholder.characterSpacing = 0f;
                        EditorUtility.SetDirty(namePlaceholder);
                    }
                }
                count++;
            }

            Transform location = left.Find("Location_Panel");
            if (location != null)
            {
                Panel(location, fill8, WizardSkin.Surface); Border(location, ring8, WizardSkin.Line);
                Text(location.Find("Location_Text (TMP)"), WizardSkin.Ink, 21f, FontStyles.Bold);
                foreach (TMP_Dropdown dropdown in location.GetComponentsInChildren<TMP_Dropdown>(true))
                    Dropdown(dropdown, fill6, ring6);
                count++;
            }

            Transform menu = left.Find("Menu_Panel");
            if (menu != null)
            {
                Panel(menu, fill8, WizardSkin.Surface); Border(menu, ring8, WizardSkin.Line);
                foreach (TMP_InputField input in menu.GetComponentsInChildren<TMP_InputField>(true))
                {
                    Panel(input.transform, fill6, WizardSkin.Field);
                    Border(input.transform, ring6, WizardSkin.LineStrong);
                    InputColors(input, 0f);
                }
                foreach (TMP_Text text in menu.GetComponentsInChildren<TMP_Text>(true))
                    if (text.name.StartsWith("Won_Text")) Text(text.transform, WizardSkin.Ink, 22f, FontStyles.Normal);
                OutlineButton(menu.Find("RemoveMenu_Button"), "−  삭제", WizardSkin.Red, fill6, ring6Bold, 16f);
                OutlineButton(menu.Find("AddMenu_Button"), "+  메뉴 추가", WizardSkin.Blue, fill6, ring6Bold, 16f);
                Text(menu.Find("MenuLimitLabel"), WizardSkin.InkSub, 17f, FontStyles.Normal);
                count++;
            }

            SolidButton(left.Find("ReturnToMainMenu_Button"), "‹  돌아가기",
                WizardSkin.Field, WizardSkin.InkSub, fill8, ring8, WizardSkin.LineStrong);
            SolidButton(left.Find("Apply_Button"), "적용",
                WizardSkin.Blue, Color.white, fill8, null, default);
            count += 2;
        }

        Transform ingredBox = canvas.Find("Ingred_box");
        if (ingredBox != null)
        {
            foreach (Transform panel in ingredBox)
            {
                if (!panel.name.StartsWith("Ingred_Panel")) continue;
                Panel(panel, fill8, WizardSkin.Surface); Border(panel, ring8, WizardSkin.Line);
                Shadow(panel.gameObject);
                foreach (TMP_Dropdown dropdown in panel.GetComponentsInChildren<TMP_Dropdown>(true))
                    Dropdown(dropdown, fill6, ring6);
                foreach (TMP_InputField input in panel.GetComponentsInChildren<TMP_InputField>(true))
                {
                    Panel(input.transform, fill6, WizardSkin.Field);
                    Border(input.transform, ring6, WizardSkin.LineStrong);
                    InputColors(input, 0f);
                }
                foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))
                    if (text.name.StartsWith("g_Text")) Text(text.transform, WizardSkin.Ink, 22f, FontStyles.Normal);
                OutlineButton(panel.Find("RemoveIngred_Button"), "−  삭제", WizardSkin.Red, fill6, ring6Bold, 14f);
                OutlineButton(panel.Find("AddIngred_Button"), "+  재료", WizardSkin.Blue, fill6, ring6Bold, 14f);
                count++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[스킨] 왼쪽/재료 패널 설문지 스킨 적용 완료 ({count}개 영역) 후 씬 저장");
    }

    // ---------- 개별 요소 ----------

    internal static void Panel(Transform target, Sprite sprite, Color color)
    {
        Image image = target != null ? target.GetComponent<Image>() : null;
        if (image == null) return;
        Undo.RecordObject(image, "설문지 스킨");
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.color = color;
        EditorUtility.SetDirty(image);
    }

    internal static void Border(Transform target, Sprite ring, Color color)
    {
        if (target == null) return;
        Transform existing = target.Find("SkinBorder");
        GameObject border = existing != null ? existing.gameObject
            : new GameObject("SkinBorder", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        if (existing == null) Undo.RegisterCreatedObjectUndo(border, "설문지 스킨");
        border.layer = target.gameObject.layer;
        border.transform.SetParent(target, false);
        border.transform.SetAsLastSibling();
        RectTransform rect = (RectTransform)border.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        // 레이아웃 그룹 안에 있어도 자리를 차지하지 않게 한다.
        LayoutElement layout = border.GetComponent<LayoutElement>() ?? border.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;
        Image image = border.GetComponent<Image>();
        image.sprite = ring;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        EditorUtility.SetDirty(border);
    }

    internal static void Shadow(GameObject target)
    {
        UnityEngine.UI.Shadow shadow = target.GetComponent<UnityEngine.UI.Shadow>();
        if (shadow == null) shadow = Undo.AddComponent<UnityEngine.UI.Shadow>(target);
        shadow.effectColor = new Color(0.08f, 0.14f, 0.23f, 0.16f);
        shadow.effectDistance = new Vector2(0f, -4f);
    }

    internal static void Text(Transform target, Color color, float size, FontStyles style)
    {
        TMP_Text text = target != null ? target.GetComponent<TMP_Text>() : null;
        if (text == null) return;
        Undo.RecordObject(text, "설문지 스킨");
        text.color = color;
        if (size > 0f) text.fontSize = size;
        text.fontStyle = style;
        EditorUtility.SetDirty(text);
    }

    internal static void InputColors(TMP_InputField input, float size)
    {
        if (input == null) return;
        if (input.textComponent != null)
            Text(input.textComponent.transform, WizardSkin.Ink, size, FontStyles.Normal);
        if (input.placeholder is TMP_Text placeholder)
            Text(placeholder.transform, WizardSkin.Mute, size, FontStyles.Normal);
        Undo.RecordObject(input, "설문지 스킨");
        input.caretColor = WizardSkin.Ink;
        input.selectionColor = new Color32(0, 122, 255, 70);
        Tint(input);
        EditorUtility.SetDirty(input);
    }

    internal static void Dropdown(TMP_Dropdown dropdown, Sprite fill, Sprite ring)
    {
        if (dropdown == null) return;
        Panel(dropdown.transform, fill, WizardSkin.Field);
        Border(dropdown.transform, ring, WizardSkin.LineStrong);
        if (dropdown.captionText != null)
            Text(dropdown.captionText.transform, WizardSkin.Ink, 0f, FontStyles.Normal);
        Transform arrow = dropdown.transform.Find("Arrow");
        if (arrow != null && arrow.GetComponent<Image>() is Image arrowImage)
        {
            Undo.RecordObject(arrowImage, "설문지 스킨");
            arrowImage.color = WizardSkin.InkSub;
        }
        if (dropdown.template != null)
        {
            Panel(dropdown.template, fill, WizardSkin.Surface);
            Border(dropdown.template, ring, WizardSkin.LineStrong);
        }
        Tint(dropdown);
    }

    internal static void OutlineButton(Transform target, string label, Color accent,
        Sprite fill, Sprite ring, float size)
    {
        if (target == null) return;
        Panel(target, fill, WizardSkin.Field);
        Border(target, ring, accent);
        Tint(target.GetComponent<Button>());
        TMP_Text text = target.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            Undo.RecordObject(text, "설문지 스킨");
            text.text = label;
            text.color = accent;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 10f;
            text.fontSizeMax = size;
            EditorUtility.SetDirty(text);
        }
    }

    internal static void SolidButton(Transform target, string label, Color fillColor, Color textColor,
        Sprite fill, Sprite ring, Color ringColor)
    {
        if (target == null) return;
        Panel(target, fill, fillColor);
        if (ring != null) Border(target, ring, ringColor);
        Tint(target.GetComponent<Button>());
        TMP_Text text = target.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            Undo.RecordObject(text, "설문지 스킨");
            text.text = label;
            text.color = textColor;
            text.fontSize = 22f;
            text.fontStyle = FontStyles.Bold;
            EditorUtility.SetDirty(text);
        }
    }

    internal static void Tint(Selectable selectable)
    {
        if (selectable == null) return;
        Undo.RecordObject(selectable, "설문지 스킨");
        selectable.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = selectable.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.94f, 0.96f, 1f, 1f);
        colors.pressedColor = new Color(0.82f, 0.86f, 0.93f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        selectable.colors = colors;
        EditorUtility.SetDirty(selectable);
    }

    // ---------- 둥근 모서리 스프라이트 에셋 ----------

    internal static Sprite EnsureSprite(string fileName, int radius, int thickness)
    {
        string path = $"{SkinFolder}/{fileName}.png";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        if (!AssetDatabase.IsValidFolder(SkinFolder))
            AssetDatabase.CreateFolder("Assets/CaptoneUI", "Skin");

        // WizardSkin과 같은 방식으로 그린 뒤 PNG로 저장한다.
        Sprite runtime = thickness > 0 ? WizardSkin.Ring(radius, thickness) : WizardSkin.Rounded(radius);
        Texture2D source = runtime.texture;
        Texture2D readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(source, rt);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        readable.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        File.WriteAllBytes(path, readable.EncodeToPNG());
        Object.DestroyImmediate(readable);
        AssetDatabase.ImportAsset(path);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.spritePixelsPerUnit = 100f;
        importer.spriteBorder = new Vector4(radius, radius, radius, radius);
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
