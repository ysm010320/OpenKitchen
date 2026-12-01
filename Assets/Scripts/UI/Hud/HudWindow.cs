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
        // 모서리 크기 손잡이 둘레 판정(px = mm): 크기, 창 안쪽으로 들어오는 만큼
        private const float CornerHitPixels = 120f;
        private const float CornerHitInsetPixels = 16f;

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

        /// <summary>
        /// 레이·손가락·마우스 입력을 붙입니다. 내용을 다 만든 뒤 한 번 부릅니다.
        /// marginPixels: 레이가 닿는 면을 창보다 사방으로 넓히는 폭. 모서리 손잡이처럼 창 밖에 있는 것도 잡히게 할 때 넓힙니다.
        /// </summary>
        public void AttachInput(float marginPixels = 16f)
        {
            if (Camera.main != null) canvas.worldCamera = Camera.main;
            inputMargin = marginPixels;
            IsdkCanvasInput.Attach(canvas, marginPixels, enablePoke: true);
        }

        // AttachInput 의 여백. 높이가 바뀌면 레이가 닿는 면도 이 여백으로 다시 맞춥니다.
        private float inputMargin = 16f;

        /// <summary>창 아래 이동 막대(그림)입니다.</summary>
        public Image MoveBar => moveBar != null ? moveBar.GetComponent<Image>() : null;

        /// <summary>
        /// 이동 막대 둘레에 잡기 쉬운 넓은 투명 판정(가로 160·세로 40px)을 붙입니다(2026-11-23, 창 옮기기).
        /// 막대 그림은 8px 로 얇아서 레이로 맞추기 어렵기 때문입니다. 판정에 붙은 오브젝트를 돌려줍니다.
        /// </summary>
        public GameObject AddMoveBarHitArea()
        {
            if (moveBar == null) return null;
            Transform existing = moveBar.parent.Find("MoveBarHit");
            if (existing != null) return existing.gameObject;

            GameObject hit = new GameObject("MoveBarHit", typeof(RectTransform), typeof(Image));
            hit.layer = uiLayer;
            RectTransform rect = (RectTransform)hit.transform;
            rect.SetParent(moveBar.parent, false);
            rect.anchorMin = moveBar.anchorMin;
            rect.anchorMax = moveBar.anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(160f, 40f);
            rect.anchoredPosition = moveBar.anchoredPosition + new Vector2(moveBar.sizeDelta.x * 0.5f, -moveBar.sizeDelta.y * 0.5f);
            Image image = hit.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            return hit;
        }

        /// <summary>
        /// 네 모서리 바깥에 창 모서리 곡선을 따라 짧은 곡선 손잡이(이동 막대와 같은 색·두께)를 붙입니다(2026-11-23, 창 크기 조절).
        /// 순서: 왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래. 각 손잡이는 잡기 쉽게 곡선을 감싼 네모 판정을 가집니다.
        /// </summary>
        public Image[] AddCornerHandles()
        {
            const int gap = 12;
            const int thickness = 8;
            int radius = CornerRadius + gap;
            Sprite arc = CornerArc(radius, thickness);
            float size = radius + thickness + 2f;
            Vector2 panelSize = content.sizeDelta;
            // 모서리 곡선의 중심(창 왼쪽 위 기준 px, 아래가 +)과 돌리는 각도
            Vector2[] centers =
            {
                new Vector2(CornerRadius, CornerRadius),
                new Vector2(panelSize.x - CornerRadius, CornerRadius),
                new Vector2(panelSize.x - CornerRadius, panelSize.y - CornerRadius),
                new Vector2(CornerRadius, panelSize.y - CornerRadius)
            };
            float[] angles = { 0f, -90f, -180f, -270f };

            Image[] handles = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject handle = new GameObject("CornerHandle" + i, typeof(RectTransform), typeof(Image));
                handle.layer = uiLayer;
                RectTransform rect = (RectTransform)handle.transform;
                rect.SetParent(transform, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                // 그림의 오른쪽 아래가 곡선 중심입니다. 그 점을 기준으로 돌려 네 모서리에 맞춥니다.
                rect.pivot = new Vector2(1f, 0f);
                rect.sizeDelta = new Vector2(size, size);
                rect.anchoredPosition = new Vector2(centers[i].x, -centers[i].y);
                rect.localEulerAngles = new Vector3(0f, 0f, angles[i]);
                Image image = handle.GetComponent<Image>();
                image.sprite = arc;
                image.raycastTarget = true;
                Track(image, HudTheme.Role.Bar);
                handles[i] = image;

                // 둘레 판정(2026-12-01): 손잡이는 평소에 숨어 있어, 곡선보다 넓은 보이지 않는 판정에 포인터가 들어오면 보이고 잡힙니다.
                // 곡선 바깥쪽으로 펼치고 창 안쪽으로는 조금만 들어옵니다(창 내용 클릭을 막지 않게). 손잡이의 자식이라 함께 돌고 함께 켜지고 꺼집니다.
                GameObject hit = new GameObject("Hit", typeof(RectTransform), typeof(Image));
                hit.layer = uiLayer;
                RectTransform hitRect = (RectTransform)hit.transform;
                hitRect.SetParent(rect, false);
                hitRect.anchorMin = hitRect.anchorMax = new Vector2(1f, 0f);
                hitRect.pivot = new Vector2(1f, 0f);
                hitRect.sizeDelta = new Vector2(CornerHitPixels, CornerHitPixels);
                hitRect.anchoredPosition = new Vector2(-CornerRadius + CornerHitInsetPixels, CornerRadius - CornerHitInsetPixels);
                Image hitImage = hit.GetComponent<Image>();
                hitImage.color = new Color(1f, 1f, 1f, 0f);
                hitImage.raycastTarget = true;
            }

            return handles;
        }

        private static readonly Dictionary<long, Sprite> ArcCache = new Dictionary<long, Sprite>();

        /// <summary>왼쪽 위 사분면에 그린 짧은 곡선(15~75도). 곡선 중심은 그림의 오른쪽 아래 모서리입니다.</summary>
        internal static Sprite CornerArc(int radius, int thickness)
        {
            long key = ((long)radius << 16) | (uint)thickness;
            if (ArcCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            int size = radius + thickness + 2;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"HudCornerArc_{radius}_{thickness}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color32[] pixels = new Color32[size * size];
            float half = thickness * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 곡선 중심(size, 0)에서 왼쪽 위 방향
                    float dx = size - (x + 0.5f);
                    float dy = y + 0.5f;
                    // 곡선 가운데 선 위에서 가장 가까운 점까지의 거리로 칠합니다(캡슐 모양).
                    // 15~75도 밖에서는 끝점까지의 거리가 되어 끝이 반원으로 둥글게 닫힙니다(2026-11-23, 뾰족한 끝 → 둥근 끝).
                    float angle = Mathf.Clamp(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, 15f, 75f) * Mathf.Deg2Rad;
                    float px = Mathf.Cos(angle) * radius;
                    float py = Mathf.Sin(angle) * radius;
                    float distance = Mathf.Sqrt((dx - px) * (dx - px) + (dy - py) * (dy - py));
                    float alpha = Mathf.Clamp01(half - distance + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            ArcCache[key] = sprite;
            return sprite;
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
            // 레이가 닿는 면도 새 높이로(2026-11-29: 길어진 창 아래 이동 막대에서 포인터가 사라지던 문제).
            IsdkCanvasInput.UpdateBounds(canvas, inputMargin);

            // 창을 옮기고 키울 수 있는 창(HudWindowPlacement)은 이동 막대 판정과 아래쪽 모서리 손잡이도 같이 내립니다(2026-11-28).
            Transform hit = moveBar.parent.Find("MoveBarHit");
            if (hit != null)
            {
                RectTransform hitRect = (RectTransform)hit;
                hitRect.anchoredPosition = new Vector2(hitRect.anchoredPosition.x,
                    moveBar.anchoredPosition.y - moveBar.sizeDelta.y * 0.5f);
            }
            for (int i = 2; i <= 3; i++)
            {
                Transform corner = transform.Find("CornerHandle" + i);
                if (corner == null) continue;
                RectTransform cornerRect = (RectTransform)corner;
                cornerRect.anchoredPosition = new Vector2(cornerRect.anchoredPosition.x, -(heightPixels - CornerRadius));
            }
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
