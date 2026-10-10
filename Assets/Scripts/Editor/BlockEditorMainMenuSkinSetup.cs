#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using S = BlockEditorSkinSetup;

/// <summary>
/// MainMenu 씬에 블록 에디터 위저드와 같은 설문지 스킨(흰 카드 + #007AFF, Noto Sans KR)을 입힌다.
/// 스프라이트·색·글꼴만 바꾸며 위치, 계층, 버튼 이벤트는 건드리지 않는다.
/// </summary>
internal static class BlockEditorMainMenuSkinSetup
{
    private const string PanelPath = "PF_Screen_MainMenuPanel (1)";

    [MenuItem("Tools/Block Editor/설문지 스킨 적용 (MainMenu)")]
    private static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "MainMenu")
        {
            Debug.LogWarning("[스킨] MainMenu 씬을 연 상태에서 실행해 주세요.");
            return;
        }

        Transform canvas = GameObject.Find("Canvas")?.transform;
        Transform root = canvas != null ? canvas.Find(PanelPath) : null;
        if (root == null)
        {
            Debug.LogError("[스킨] MainMenu 패널을 찾지 못했습니다.");
            return;
        }

        Sprite fill12 = S.EnsureSprite("round_fill_r12", 12, 0);
        Sprite fill8 = S.EnsureSprite("round_fill_r8", 8, 0);
        Sprite fill6 = S.EnsureSprite("round_fill_r6", 6, 0);
        Sprite ring12 = S.EnsureSprite("round_ring_r12_1", 12, 1);
        Sprite ring8 = S.EnsureSprite("round_ring_r8_1", 8, 1);
        Sprite ring6 = S.EnsureSprite("round_ring_r6_1", 6, 1);
        Sprite ring8Bold = S.EnsureSprite("round_ring_r8_2", 8, 2);

        ApplyFont(canvas);

        // 배경: 위저드 톤의 설문지 배경 이미지(식당 일러스트 대신), 위에 덮던 막은 투명하게
        Image background = canvas.Find("RestaurantBackground")?.GetComponent<Image>();
        if (background != null)
        {
            const string backgroundPath = "Assets/Resources/UI/MainMenuSurveyBackground.png";
            if (AssetImporter.GetAtPath(backgroundPath) is TextureImporter importer &&
                importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            Undo.RecordObject(background, "설문지 스킨");
            background.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(backgroundPath);
            background.type = Image.Type.Simple;
            background.color = background.sprite != null ? Color.white : (Color)WizardSkin.Page;
            EditorUtility.SetDirty(background);
        }
        Image veil = root.GetComponent<Image>();
        if (veil != null)
        {
            Undo.RecordObject(veil, "설문지 스킨");
            veil.color = new Color(1f, 1f, 1f, 0f);
            EditorUtility.SetDirty(veil);
        }

        // 제목
        Transform title = root.Find("Text (TMP)");
        S.Text(title, WizardSkin.Ink, 0f, FontStyles.Bold);
        if (title != null) S.Text(title.Find("Text (TMP)"), WizardSkin.Blue, 0f, FontStyles.Bold);

        // 상단·하단 버튼
        Button(root.Find("Header/Button_Quit"), false, fill8, ring8);
        Button(root.Find("Header/Button_Help"), false, fill8, ring8);
        Button(root.Find("Footer/Button_Continue"), false, fill8, ring8);
        Button(root.Find("Footer/Button_Load"), false, fill8, ring8);
        Button(root.Find("Footer/Button_NewGame"), true, fill8, ring8);

        // 불러오기 창
        Transform load = root.Find("LoadProjectPanel");
        if (load != null)
        {
            Card(load, fill12, ring12);
            S.Text(load.Find("Text_Title"), WizardSkin.Ink, 0f, FontStyles.Bold);
            Transform project = load.Find("Button_ProjectName");
            S.Panel(project, fill8, WizardSkin.SubSurface);
            S.Border(project, ring8, WizardSkin.Line);
            S.Tint(project != null ? project.GetComponent<Button>() : null);
            if (project != null) S.Text(project.Find("Text_ProjectName"), WizardSkin.Ink, 0f, FontStyles.Normal);
            Close(load.Find("Button_Load_Close"), fill6, ring6);
        }

        // 새로 만들기 창
        Transform newGame = root.Find("PF_Screen_NewGamePanel (2)");
        if (newGame != null)
        {
            Dim(newGame);
            Transform container = newGame.Find("AccordionContainer");
            if (container != null)
            {
                Card(container, fill12, ring12);
                foreach (string header in new[] { "Button_Custom", "Button_Preset" })
                {
                    Transform button = container.Find(header);
                    S.Panel(button, fill8, WizardSkin.SubSurface);
                    S.Border(button, ring8, WizardSkin.Line);
                    S.Tint(button != null ? button.GetComponent<Button>() : null);
                    if (button != null)
                        S.Text(button.GetComponentInChildren<TMP_Text>(true)?.transform,
                            WizardSkin.Ink, 0f, FontStyles.Bold);
                }

                foreach (string fields in new[] { "CustomFields", "PresetFields" })
                {
                    Transform panel = container.Find(fields);
                    S.Panel(panel, fill8, WizardSkin.Surface);
                    S.Border(panel, ring8, WizardSkin.Line);
                }

                Transform field = container.Find("CustomFields/Field_RestaurantName");
                if (field != null)
                {
                    S.Text(field.Find("Name"), WizardSkin.Ink, 0f, FontStyles.Bold);
                    TMP_InputField input = field.GetComponentInChildren<TMP_InputField>(true);
                    if (input != null)
                    {
                        S.Panel(input.transform, fill6, WizardSkin.Surface);
                        S.Border(input.transform, ring8Bold, WizardSkin.Blue);
                        S.InputColors(input, 0f);
                    }
                }

                Transform create = container.Find("CustomFields/Button_Create");
                S.Panel(create, fill8, WizardSkin.Blue);
                S.Tint(create != null ? create.GetComponent<Button>() : null);
                if (create != null)
                    S.Text(create.GetComponentInChildren<TMP_Text>(true)?.transform,
                        WizardSkin.Surface, 0f, FontStyles.Bold);

                Close(container.Find("Button_New_Close"), fill6, ring6);
            }
        }

        // 사용법 창
        Transform help = canvas.Find("HelpPanel");
        if (help != null)
        {
            Dim(help);
            Transform card = help.Find("PanelBackground");
            Card(card, fill12, ring12);
            if (card != null) S.Text(card.Find("Text_Title"), WizardSkin.Ink, 0f, FontStyles.Bold);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[스킨] MainMenu 설문지 스킨 적용 완료 후 씬 저장");
    }

    /// <summary>씬의 HiKR/기본 TMP 글꼴을 Noto Sans KR로 바꾼다(위저드와 동일).</summary>
    private static void ApplyFont(Transform canvas)
    {
        TMP_FontAsset regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/CaptoneUI/Fonts/NotoSansKR-Regular SDF.asset");
        TMP_FontAsset legacy = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/CaptoneUI/Fonts/HiKR-ExtraBold SDF.asset");
        if (regular == null) return;

        foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.font != null && text.font != legacy &&
                !text.font.name.StartsWith("LiberationSans")) continue;
            Undo.RecordObject(text, "Noto Sans KR 폰트 적용");
            text.font = regular;
            text.fontSharedMaterial = regular.material;
            EditorUtility.SetDirty(text);
        }
    }

    private static void Button(Transform target, bool primary, Sprite fill, Sprite ring)
    {
        if (target == null) return;
        S.Panel(target, fill, primary ? WizardSkin.Blue : WizardSkin.Surface);
        if (!primary) S.Border(target, ring, WizardSkin.Line);
        S.Shadow(target.gameObject);
        S.Tint(target.GetComponent<Button>());
        TMP_Text label = target.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            S.Text(label.transform, primary ? WizardSkin.Surface : WizardSkin.Ink, 0f, FontStyles.Bold);
    }

    private static void Card(Transform target, Sprite fill, Sprite ring)
    {
        if (target == null) return;
        S.Panel(target, fill, WizardSkin.Surface);
        S.Border(target, ring, WizardSkin.Line);
        S.Shadow(target.gameObject);
    }

    private static void Close(Transform target, Sprite fill, Sprite ring)
    {
        if (target == null) return;
        S.Panel(target, fill, WizardSkin.SubSurface);
        S.Border(target, ring, WizardSkin.Line);
        S.Tint(target.GetComponent<Button>());
        TMP_Text label = target.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            Undo.RecordObject(label, "설문지 스킨");
            label.text = "×";
            label.color = WizardSkin.InkSub;
            label.fontStyle = FontStyles.Bold;
            EditorUtility.SetDirty(label);
        }
    }

    private static void Dim(Transform target)
    {
        Image image = target != null ? target.GetComponent<Image>() : null;
        if (image == null) return;
        Undo.RecordObject(image, "설문지 스킨");
        image.color = new Color(0.08f, 0.08f, 0.1f, 0.45f);
        EditorUtility.SetDirty(image);
    }
}
#endif
