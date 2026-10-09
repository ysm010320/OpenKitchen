#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// 블록 에디터 위저드 씬의 글꼴을 Noto Sans KR(Regular/Bold)로 바꾼다.
/// 프로젝트의 NotoSansKR.ttf는 가변 폰트(기본 굵기 Thin)라 TMP에서 가늘게 나오므로
/// 굵기가 고정된 OTF로 TMP 폰트 에셋을 만든다. 글자 모양만 바뀌고 기능에는 영향이 없다.
/// </summary>
internal static class BlockEditorFontSetup
{
    private const string FontFolder = "Assets/CaptoneUI/Fonts";
    private const string RegularSource = FontFolder + "/NotoSansKR-Regular.otf";
    private const string BoldSource = FontFolder + "/NotoSansKR-Bold.otf";
    private const string RegularAssetPath = FontFolder + "/NotoSansKR-Regular SDF.asset";
    private const string BoldAssetPath = FontFolder + "/NotoSansKR-Bold SDF.asset";
    private const string LegacyFontPath = FontFolder + "/HiKR-ExtraBold SDF.asset";

    private static readonly string[] FallbackPaths =
    {
        FontFolder + "/CheckmarkFallback SDF.asset",
        LegacyFontPath
    };

    [MenuItem("Tools/Block Editor/Noto Sans KR 폰트 적용")]
    private static void ApplyToWizardScene()
    {
        TMP_FontAsset regular = CreateOrLoad(RegularSource, RegularAssetPath);
        TMP_FontAsset bold = CreateOrLoad(BoldSource, BoldAssetPath);
        if (regular == null || bold == null)
        {
            Debug.LogError("[폰트] Noto Sans KR TMP 에셋을 만들지 못했습니다.");
            return;
        }

        // FontStyles.Bold 글자는 가짜 굵게 대신 Bold 파일을 쓰도록 연결
        regular.fontWeightTable[7].regularTypeface = bold;

        // ✓ 같은 기호가 없을 때 기존 폰트에서 찾도록 대체 폰트 연결
        foreach (TMP_FontAsset font in new[] { regular, bold })
        {
            if (font.fallbackFontAssetTable == null)
                font.fallbackFontAssetTable = new List<TMP_FontAsset>();
            foreach (string path in FallbackPaths)
            {
                TMP_FontAsset fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (fallback != null && !font.fallbackFontAssetTable.Contains(fallback))
                    font.fallbackFontAssetTable.Add(fallback);
            }
            EditorUtility.SetDirty(font);
        }
        AssetDatabase.SaveAssets();

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "BlockEditorWizard")
        {
            Debug.LogWarning("[폰트] BlockEditorWizard 씬을 연 상태에서 실행해 주세요. 폰트 에셋만 만들었습니다.");
            return;
        }

        TMP_FontAsset legacy = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LegacyFontPath);
        int fieldCount = 0;
        int textCount = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            // 컴포넌트의 TMP_FontAsset 참조 칸(uiFont, blockEditorFont 등)
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour is TMP_Text) continue;
                SerializedObject serialized = new SerializedObject(behaviour);
                SerializedProperty property = serialized.GetIterator();
                bool changed = false;
                while (property.NextVisible(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (property.objectReferenceValue is TMP_FontAsset current &&
                        (current == legacy || current == null))
                    {
                        property.objectReferenceValue = regular;
                        changed = true;
                        fieldCount++;
                    }
                }
                if (changed) serialized.ApplyModifiedProperties();
            }

            // 씬에 저장된 TMP 글자(왼쪽 패널, 재료 패널 템플릿 포함)
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font != null && text.font != legacy &&
                    !text.font.name.StartsWith("LiberationSans")) continue;
                Undo.RecordObject(text, "Noto Sans KR 폰트 적용");
                text.font = regular;
                text.fontSharedMaterial = regular.material;
                EditorUtility.SetDirty(text);
                textCount++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[폰트] Noto Sans KR 적용 완료: 폰트 참조 {fieldCount}곳, 글자 {textCount}개 변경 후 씬 저장");
    }

    private static TMP_FontAsset CreateOrLoad(string sourcePath, string assetPath)
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;

        Font source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
        if (source == null)
        {
            Debug.LogError($"[폰트] 원본 폰트를 찾지 못했습니다: {sourcePath}");
            return null;
        }

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            source, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048,
            AtlasPopulationMode.Dynamic, true);
        if (fontAsset == null) return null;

        fontAsset.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        AssetDatabase.CreateAsset(fontAsset, assetPath);

        // 아틀라스 텍스처와 머티리얼을 같은 에셋 안에 저장해야 씬을 다시 열어도 유지된다.
        Texture2D atlas = fontAsset.atlasTextures[0];
        atlas.name = fontAsset.name + " Atlas";
        AssetDatabase.AddObjectToAsset(atlas, fontAsset);
        fontAsset.material.name = fontAsset.name + " Material";
        AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

        // 자주 쓰는 글자를 미리 그려 둔다(나머지는 실행 중 자동 추가).
        fontAsset.TryAddCharacters(
            "레스토랑 운영 설정 진행 단계 전체 손님 자동 착석 메뉴 주문 서빙 식사 돌발상황 " +
            "이전 다음 시뮬레이션 테스트 식당 이름을 적어주세요 위치 재료 추가 삭제 적용 돌아가기 " +
            "0123456789 원 g % 초 명 ※ ‹ › ▼ − +", out _);

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        return fontAsset;
    }
}
#endif
