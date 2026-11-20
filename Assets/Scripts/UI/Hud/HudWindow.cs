using System.Collections.Generic;
using NodeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 새 디자인 HUD 창 하나입니다(2026-11-18). 공간에 놓이는 월드 캔버스 + 둥근 바탕 + 아래 이동 막대로 만들고,
    /// 안에 글자·버튼을 픽셀 좌표(왼쪽 위 기준)로 붙입니다. 나중에 공통 창 프리팹으로 옮길 때 이 구성을 그대로 씁니다.
    /// - 색은 HudTheme 의 역할(Role)로 지정해, 테마가 바뀌면 열린 창도 바로 바뀝니다.
    /// - 주방(전체 패스스루)은 UI 레이어만 그리므로 모든 오브젝트를 UI 레이어에 둡니다.
    /// - 버튼은 Meta 레이·손가락 누르기(IsdkCanvasInput), PC 에서는 마우스로 누릅니다.
    /// - 이동 막대는 지금은 모양만 있습니다(잡아서 옮기기는 다음 단계).
    /// </summary>
    public sealed class HudWindow : MonoBehaviour
    {
        /// <summary>캔버스 1픽셀이 공간에서 차지하는 크기(m). 360px 창이 0.36m 가 됩니다.</summary>
        public const float MetersPerPixel = 0.001f;

        private const int CornerRadius = 24;

        private static TMP_FontAsset hudFont;

        /// <summary>
        /// 게임 글꼴(2026-11-20 결정: HiKR ExtraBold). 새 디자인 창과 시뮬레이션 글자가 모두 이 글꼴을 씁니다.
        /// 씬이 시작할 때 SetFont 로 정합니다(시뮬레이션: simulationUIFont, 결과 씬: 예전 결과 판의 글꼴).
        /// 예전에는 TMPUIRuntimeConverter 가 매 프레임 글꼴을 다시 정해서, 창을 만든 시점에 따라 글꼴이 달랐습니다.
        /// </summary>
        public static TMP_FontAsset HudFont => hudFont != null ? hudFont : TMPUIRuntimeConverter.KoreanFont;

        public static void SetFont(TMP_FontAsset font)
        {
            if (font != null) hudFont = font;
        }

        private readonly List<KeyValuePair<Graphic, HudTheme.Role>> themed = new List<KeyValuePair<Graphic, HudTheme.Role>>();
        private Canvas canvas;
        private RectTransform content;
        private RectTransform moveBar;
        private int uiLayer;

        public RectTransform Content => content;
        public Canvas Canvas => canvas;

        /// <summary>
        /// 창을 만듭니다. pivotTop 이면 창의 기준점이 위쪽 가운데라서, SetHeight 로 높이를 바꿔도 위쪽은 그대로이고
        /// 아래로만 늘어납니다(내용에 따라 높이가 바뀌는 상태 창용).
        /// </summary>
        public static HudWindow Create(string objectName, Vector2 sizePixels, bool pivotTop = false)
        {
            int layer = LayerMask.NameToLayer("UI");
            if (layer < 0) layer = 5;

            GameObject root = new GameObject(objectName, typeof(RectTransform));
            root.layer = layer;
            HudWindow window = root.AddComponent<HudWindow>();
            window.uiLayer = layer;

            window.canvas = root.AddComponent<Canvas>();
            window.canvas.renderMode = RenderMode.WorldSpace;
            window.canvas.sortingOrder = 700;
            root.AddComponent<GraphicRaycaster>();

            // 캔버스는 이동 막대까지 포함하도록 아래로 조금 더 큽니다.
            RectTransform rootRect = (RectTransform)root.transform;
            if (pivotTop) rootRect.pivot = new Vector2(0.5f, 1f);
            rootRect.sizeDelta = new Vector2(sizePixels.x, sizePixels.y + 28f);
            rootRect.localScale = Vector3.one * MetersPerPixel;

            Image panel = window.AddImage(rootRect, new Rect(0f, 0f, sizePixels.x, sizePixels.y), HudTheme.Role.Surface, CornerRadius);
            panel.name = "Panel";
            window.content = panel.rectTransform;

            Image bar = window.AddImage(rootRect, new Rect(sizePixels.x * 0.5f - 40f, sizePixels.y + 14f, 80f, 8f), HudTheme.Role.Bar, 4);
            bar.name = "MoveBar";
            bar.raycastTarget = false;
            window.moveBar = bar.rectTransform;

            HudTheme.Changed += window.ApplyTheme;
            return window;
        }

        private void OnDestroy()
        {
            HudTheme.Changed -= ApplyTheme;
        }

        /// <summary>레이·손가락·마우스 입력을 붙입니다. 내용을 다 만든 뒤 한 번 부릅니다.</summary>
        public void AttachInput()
        {
            if (Camera.main != null) canvas.worldCamera = Camera.main;
            IsdkCanvasInput.Attach(canvas, 16f, enablePoke: true);
        }

        /// <summary>그림 없는 빈 묶음(페이지 등)을 붙입니다. 안에 다른 요소를 넣고 통째로 켜고 끌 때 씁니다.</summary>
        public RectTransform AddGroup(RectTransform parent, Rect rectPixels, string groupName)
        {
            return NewChild(parent, groupName, rectPixels);
        }

        /// <summary>왼쪽 위 기준 픽셀 위치로 둥근 면을 붙입니다.</summary>
        public Image AddImage(RectTransform parent, Rect rectPixels, HudTheme.Role role, int radius)
        {
            RectTransform rect = NewChild(parent, "Image", rectPixels);
            Image image = rect.gameObject.AddComponent<Image>();
            if (radius > 0) WizardSkin.MakeRounded(image, radius);
            Track(image, role);
            return image;
        }

        /// <summary>컨트롤러 버튼 아이콘을 붙입니다. 색은 역할(Role)로 칠합니다.</summary>
        public Image AddIcon(RectTransform parent, Rect rectPixels, ControllerIcons.Button button, HudTheme.Role role)
        {
            RectTransform rect = NewChild(parent, "Icon_" + button, rectPixels);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = ControllerIcons.Get(button);
            image.preserveAspect = true;
            image.raycastTarget = false;
            Track(image, role);
            return image;
        }

        public TextMeshProUGUI AddText(RectTransform parent, Rect rectPixels, string text, float size,
            HudTheme.Role role, TextAlignmentOptions alignment, bool bold = false)
        {
            RectTransform rect = NewChild(parent, "Text", rectPixels);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = HudFont;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            Track(label, role);
            return label;
        }

        /// <summary>바탕 면 + 가운데 글자로 된 버튼을 붙입니다.</summary>
        public Button AddButton(RectTransform parent, Rect rectPixels, string text, float size,
            HudTheme.Role fillRole, HudTheme.Role textRole, int radius, UnityAction onClick)
        {
            Image face = AddImage(parent, rectPixels, fillRole, radius);
            face.name = "Button";
            Button button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            WizardSkin.TintTransition(button);
            if (onClick != null) button.onClick.AddListener(onClick);

            TextMeshProUGUI label = AddText(face.rectTransform, new Rect(0f, 0f, rectPixels.width, rectPixels.height),
                text, size, textRole, TextAlignmentOptions.Center, true);
            label.name = "Label";
            return button;
        }

        /// <summary>이미 붙인 그래픽의 역할을 바꿉니다(고른 항목 표시 등).</summary>
        public void SetRole(Graphic graphic, HudTheme.Role role)
        {
            for (int i = 0; i < themed.Count; i++)
            {
                if (themed[i].Key != graphic) continue;
                themed[i] = new KeyValuePair<Graphic, HudTheme.Role>(graphic, role);
                graphic.color = HudTheme.Get(role);
                return;
            }

            Track(graphic, role);
        }

        public void ApplyTheme()
        {
            foreach (KeyValuePair<Graphic, HudTheme.Role> pair in themed)
            {
                if (pair.Key != null) pair.Key.color = HudTheme.Get(pair.Value);
            }
        }

        public void Show(bool visible)
        {
            gameObject.SetActive(visible);
        }

        /// <summary>바탕 높이(픽셀)를 바꿉니다. 이동 막대도 바탕 바로 아래로 따라갑니다.</summary>
        public void SetHeight(float heightPixels)
        {
            float width = content.sizeDelta.x;
            if (Mathf.Approximately(content.sizeDelta.y, heightPixels)) return;
            ((RectTransform)transform).sizeDelta = new Vector2(width, heightPixels + 28f);
            content.sizeDelta = new Vector2(width, heightPixels);
            moveBar.anchoredPosition = new Vector2(moveBar.anchoredPosition.x, -(heightPixels + 14f));
        }

        /// <summary>창 아래 이동 막대를 보이거나 숨깁니다(버튼처럼 쓰는 작은 창은 숨김).</summary>
        public void SetMoveBarVisible(bool visible)
        {
            moveBar.gameObject.SetActive(visible);
        }

        /// <summary>창의 공간 크기(m)입니다. 바탕만 셉니다.</summary>
        public Vector2 SizeMeters => content.sizeDelta * transform.lossyScale.x;

        private void Track(Graphic graphic, HudTheme.Role role)
        {
            graphic.color = HudTheme.Get(role);
            themed.Add(new KeyValuePair<Graphic, HudTheme.Role>(graphic, role));
        }

        private RectTransform NewChild(RectTransform parent, string childName, Rect rectPixels)
        {
            GameObject child = new GameObject(childName, typeof(RectTransform));
            child.layer = uiLayer;
            RectTransform rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(rectPixels.x, -rectPixels.y);
            rect.sizeDelta = new Vector2(rectPixels.width, rectPixels.height);
            return rect;
        }
    }
}
