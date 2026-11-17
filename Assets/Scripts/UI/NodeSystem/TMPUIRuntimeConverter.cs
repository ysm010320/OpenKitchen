using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace NodeSystem
{
    /// <summary>
    /// 기존 Unity Text를 같은 모양의 TextMeshProUGUI로 표시했음.
    /// 기존 InputField와 Dropdown의 데이터 연결은 유지하고 TMP가 화면 출력만 담당했음.
    /// </summary>
    public sealed class TMPUIRuntimeConverter : MonoBehaviour
    {
        private static TMP_FontAsset koreanFont;

        /// <summary>씬에서 지정한 메인 메뉴용 TMP 폰트를 블록 에디터 전체에 사용했음.</summary>
        public static void ConfigureFont(TMP_FontAsset fontAsset)
        {
            if (fontAsset != null)
                koreanFont = fontAsset;
        }
        private int nextRefreshFrame;

        public static TMP_FontAsset KoreanFont
        {
            get
            {
                if (koreanFont != null) return koreanFont;

                // 씬 참조가 없을 때만 프로젝트에 포함한 Noto Sans KR을 안전 폰트로 사용했음.
                Font source = Resources.Load<Font>("Fonts/NotoSansKR");
                if (source == null)
                {
                    string[] fallbackNames = { "Malgun Gothic", "맑은 고딕", "Arial Unicode MS", "Arial" };
                    foreach (string fontName in fallbackNames)
                    {
                        source = Font.CreateDynamicFontFromOSFont(fontName, 48);
                        if (source != null) break;
                    }
                }

                if (source == null)
                {
                    Debug.LogError("[TMP 한글 테스트] NotoSansKR 원본 폰트를 불러오지 못했음.");
                    koreanFont = TMP_Settings.defaultFontAsset;
                    return koreanFont;
                }

                koreanFont = TMP_FontAsset.CreateFontAsset(
                    source, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024,
                    AtlasPopulationMode.Dynamic, true);
                if (koreanFont == null)
                {
                    Debug.LogError("[TMP 한글 테스트] TMP 폰트 생성에 실패해 기본 TMP 폰트를 사용했음.");
                    koreanFont = TMP_Settings.defaultFontAsset;
                    return koreanFont;
                }

                koreanFont.name = "Noto Sans KR TMP Runtime Font";
                koreanFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;

                const string koreanTestText = "손님 입장 자동 착석 메뉴 주문 음식 조리 서빙 식사 기다리기 돌발상황";
                bool koreanReady = koreanFont.TryAddCharacters(
                    koreanTestText, out string missingCharacters, false);
                if (!koreanReady)
                    Debug.LogError($"[TMP 한글 테스트] 만들지 못한 글자: {missingCharacters}");
                else
                    Debug.Log("[TMP 한글 테스트] 블록 에디터 한글 글리프 생성 성공했음.");

                return koreanFont;
            }
        }

        public static void InstallOn(Canvas canvas)
        {
            if (canvas == null) return;
            TMPUIRuntimeConverter converter = canvas.GetComponent<TMPUIRuntimeConverter>();
            if (converter == null) converter = canvas.gameObject.AddComponent<TMPUIRuntimeConverter>();
            converter.ConvertAllNow();
        }

        private void LateUpdate()
        {
            // 드롭다운처럼 실행 중 만들어지는 글자도 TMP로 바꾸기 위해 간격을 두고 다시 확인했음.
            if (Time.frameCount < nextRefreshFrame) return;
            nextRefreshFrame = Time.frameCount + 30;
            ConvertAllNow();
        }

        public void ConvertAllNow()
        {
            foreach (Text legacyText in GetComponentsInChildren<Text>(true))
            {
                if (legacyText.GetComponent<LegacyTextTMPMirror>() == null)
                    legacyText.gameObject.AddComponent<LegacyTextTMPMirror>();
            }

            // TMP 글자는 버튼의 GraphicRaycaster보다 앞에서 클릭을 가로채지 않게 했음.
            foreach (TMP_Text tmpText in GetComponentsInChildren<TMP_Text>(true))
            {
                tmpText.font = KoreanFont;
                tmpText.raycastTarget = false;
            }

            Debug.Assert(GetComponentsInChildren<TMP_Text>(true).Length > 0,
                "[TMP UI 테스트] 블록 에디터에서 TMP 글자를 찾지 못했음.");
        }
    }

    /// <summary>기존 UI 컴포넌트의 값을 TMP 화면 글자에 계속 복사했음.</summary>
    public sealed class LegacyTextTMPMirror : MonoBehaviour
    {
        private Text source;
        private TextMeshProUGUI target;
        private Color visibleColor;

        private void Awake()
        {
            source = GetComponent<Text>();
            if (source == null) return;

            visibleColor = source.color;
            GameObject overlay = new GameObject("TMP_Display", typeof(RectTransform), typeof(CanvasRenderer));
            overlay.transform.SetParent(transform, false);
            RectTransform rect = overlay.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            target = overlay.AddComponent<TextMeshProUGUI>();
            target.font = TMPUIRuntimeConverter.KoreanFont;
            target.raycastTarget = false;
            target.enableWordWrapping = source.horizontalOverflow != HorizontalWrapMode.Overflow;

            source.raycastTarget = false;
            // 원본 글자는 투명도 0으로 숨기는데, <color=#...> 같은 색 태그는 그 투명도를 무시하고 그려져
            // TMP 글자 위에 얇은 글자가 겹쳐 보였습니다. 원본은 태그를 해석하지 않게 해서 완전히 숨깁니다.
            // (TMP 쪽은 source.text 를 그대로 받아 태그를 정상 처리합니다.)
            source.supportRichText = false;
            Color hidden = source.color;
            hidden.a = 0f;
            source.color = hidden;
            CopyValues();
        }

        private void LateUpdate()
        {
            // 대시보드가 매 프레임 Legacy Text 색상을 다시 지정해도 원본 글자가 보이지 않게 유지했음.
            if (source != null)
            {
                // 다른 스크립트가 Legacy Text 에 새 색을 지정하면(알파가 0이 아닌 값) 그 색을 TMP 글자에도 반영합니다.
                // 이전에는 처음 색만 고정되어 이후 색 변화(경고 색 등)가 화면에 나오지 않았습니다.
                Color current = source.color;
                if (current.a > 0.001f) visibleColor = current;

                Color hidden = current;
                hidden.a = 0f;
                source.color = hidden;
            }

            CopyValues();
        }

        private void CopyValues()
        {
            if (source == null || target == null) return;
            target.text = source.text;
            target.fontSize = source.fontSize;
            target.fontStyle = source.fontStyle == FontStyle.Bold ? FontStyles.Bold : FontStyles.Normal;
            target.color = visibleColor;
            target.alignment = ConvertAlignment(source.alignment);
            target.enableAutoSizing = source.resizeTextForBestFit;
            if (target.enableAutoSizing)
            {
                target.fontSizeMin = Mathf.Max(8f, source.resizeTextMinSize);
                target.fontSizeMax = Mathf.Max(target.fontSizeMin, source.resizeTextMaxSize);
            }
        }

        private static TextAlignmentOptions ConvertAlignment(TextAnchor value)
        {
            switch (value)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }
    }
}
