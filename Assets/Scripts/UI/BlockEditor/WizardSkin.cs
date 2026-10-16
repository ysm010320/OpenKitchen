using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 블록 에디터 위저드의 화이트 카드 + 블루 포인트(컨설팅 설문지) 스킨.
/// 색과 둥근 모서리 스프라이트만 담당하고, 버튼 이벤트나 데이터 흐름에는 관여하지 않는다.
/// 스프라이트는 이미지 에셋 없이 실행 중에 직접 그려서 캐시한다.
/// </summary>
public static class WizardSkin
{
    // 카드 #F4F5F7 · 화면 #EEEFF2 · 조작 칸 #E4E6EA · Dividers #E0E0E0 ·
    // Primary #007AFF · Text/icons(Primary 위) #FFFFFF
    public static readonly Color32 Page = new Color32(238, 239, 242, 255);        // #EEEFF2
    public static readonly Color32 Surface = new Color32(244, 245, 247, 255);     // #F4F5F7
    public static readonly Color32 Field = new Color32(228, 230, 234, 255);       // #E4E6EA
    public static readonly Color32 SubSurface = new Color32(231, 233, 237, 255);  // #E7E9ED
    public static readonly Color32 Line = new Color32(224, 224, 224, 255);        // #E0E0E0
    public static readonly Color32 LineStrong = new Color32(224, 224, 224, 255);  // #E0E0E0
    public static readonly Color32 Ink = new Color32(28, 28, 30, 255);
    public static readonly Color32 InkSub = new Color32(72, 72, 74, 255);
    public static readonly Color32 Mute = new Color32(142, 142, 147, 255);
    public static readonly Color32 Blue = new Color32(0, 122, 255, 255);          // #007AFF
    public static readonly Color32 BlueDeep = new Color32(0, 98, 204, 255);
    public static readonly Color32 BlueSoft = new Color32(231, 233, 237, 255);    // #E7E9ED
    public static readonly Color32 Red = new Color32(229, 72, 77, 255);
    public static readonly Color32 RedSoft = new Color32(255, 241, 241, 255);
    public static readonly Color32 Option = new Color32(124, 124, 128, 255);
    public static readonly Color32 Dim = new Color32(13, 20, 33, 170);

    /// <summary>단계별 블록 카테고리 색(손님·착석·주문·식사·돌발상황).</summary>
    public static readonly Color32[] StepAccents =
    {
        new Color32(0, 122, 255, 255),
        new Color32(22, 163, 106, 255),
        new Color32(212, 154, 31, 255),
        new Color32(86, 96, 122, 255),
        new Color32(142, 79, 184, 255)
    };

    public static Color32 StepAccent(int step) =>
        StepAccents[Mathf.Clamp(step, 0, StepAccents.Length - 1)];

    private static readonly Dictionary<long, Sprite> Cache = new Dictionary<long, Sprite>();

    /// <summary>채워진 둥근 사각형(9-slice).</summary>
    public static Sprite Rounded(int radius) => Build(radius, 0);

    /// <summary>테두리만 있는 둥근 사각형(9-slice). 버튼/카드 외곽선용.</summary>
    public static Sprite Ring(int radius, int thickness) => Build(radius, thickness);

    /// <summary>원(단계 표시용).</summary>
    public static Sprite Circle() => Build(32, 0);

    public static Sprite CircleRing(int thickness) => Build(32, thickness);

    private static Sprite Build(int radius, int thickness)
    {
        radius = Mathf.Clamp(radius, 1, 64);
        long key = ((long)radius << 16) | (uint)thickness;
        if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int size = radius * 2 + 2;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = $"WizardSkin_{radius}_{thickness}",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color32[] pixels = new Color32[size * size];
        float inner = radius - thickness;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 가운데 2px 띠는 9-slice 늘어나는 구간이므로 모서리 원 중심을 바깥쪽에 둔다.
                float cx = x < radius ? radius : (x > size - 1 - radius ? size - radius : x + 0.5f);
                float cy = y < radius ? radius : (y > size - 1 - radius ? size - radius : y + 0.5f);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float outerAlpha = Mathf.Clamp01(radius - d + 0.5f);
                float alpha = outerAlpha;
                if (thickness > 0)
                    alpha *= Mathf.Clamp01(d - inner + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));
        sprite.name = texture.name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        Cache[key] = sprite;
        return sprite;
    }

    /// <summary>Image를 둥근 9-slice로 만든다. 색은 그대로 둔다.</summary>
    public static void MakeRounded(Image image, int radius)
    {
        if (image == null) return;
        image.sprite = Rounded(radius);
        image.type = Image.Type.Sliced;
        image.fillCenter = true;
        image.pixelsPerUnitMultiplier = 1f;
    }

    /// <summary>대상 아래에 클릭을 막지 않는 외곽선 이미지를 붙인다.</summary>
    public static Image AddBorder(RectTransform target, Color color, int radius, int thickness = 1)
    {
        if (target == null) return null;
        Transform existing = target.Find("Border");
        GameObject borderObject = existing != null
            ? existing.gameObject
            : new GameObject("Border", typeof(RectTransform));
        borderObject.layer = target.gameObject.layer;
        borderObject.transform.SetParent(target, false);
        RectTransform rect = borderObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.SetAsLastSibling();

        Image image = borderObject.GetComponent<Image>();
        if (image == null) image = borderObject.AddComponent<Image>();
        image.sprite = Ring(radius, thickness);
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>은은한 카드 그림자(기존 두꺼운 블록 테두리/그림자 대체).</summary>
    public static void SoftShadow(GameObject target, float alpha = 0.12f, float distance = 3f)
    {
        if (target == null) return;
        foreach (Outline outline in target.GetComponents<Outline>())
            outline.enabled = false;

        Shadow shadow = null;
        foreach (Shadow component in target.GetComponents<Shadow>())
        {
            if (component.GetType() == typeof(Shadow)) { shadow = component; break; }
        }
        if (shadow == null) shadow = target.AddComponent<Shadow>();
        shadow.enabled = true;
        shadow.effectColor = new Color(0.08f, 0.14f, 0.23f, alpha);
        shadow.effectDistance = new Vector2(0f, -distance);
        shadow.useGraphicAlpha = true;
    }

    public static void NoEffects(GameObject target)
    {
        if (target == null) return;
        foreach (Shadow shadow in target.GetComponents<Shadow>())
            shadow.enabled = false;
    }

    /// <summary>버튼 눌림/호버 색 변화를 밝기 기반의 은은한 틴트로 맞춘다.</summary>
    public static void TintTransition(Button button)
    {
        if (button == null) return;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.94f, 0.96f, 1f, 1f);
        colors.pressedColor = new Color(0.82f, 0.86f, 0.93f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }
}
