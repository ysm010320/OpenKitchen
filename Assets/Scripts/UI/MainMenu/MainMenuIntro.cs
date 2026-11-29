using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 메인메뉴 인트로. 메인메뉴가 앱의 첫 씬일 때만 한 번 재생합니다
/// (다른 씬에서 시작했거나 다른 씬에서 메인메뉴로 돌아올 때는 재생하지 않음. 빌드에서는 Unity 로고 다음).
///
/// 1. 어두운 배경에서 OpenKitchen 제목이 흰 글씨로 페이드인하고 화면 클릭을 기다린다.
///    기다리는 동안 제목 아래에 "아무 곳이나 누르세요"가 숨쉬듯 깜빡인다.
/// 2. 클릭하면 배경이 걷히고, 제목이 작아지며 제자리로 가면서 원래 글씨 색(검정)으로 바뀐다.
/// 3. 메뉴 버튼들이 위에서 떨어져 자리 잡는다.
/// 4. 기울어진 "외식업"이 도장 찍듯 쿵 떨어지고(소리), 먼지가 잠깐 일어난다.
///
/// 순서·조건·위치는 이 코드가, 시간과 움직임 곡선은 Resources/MainMenuIntroSettings 에셋이 정한다.
/// 메인메뉴 씬 파일은 고치지 않고, 씬에 있는 제목·버튼을 그대로 움직인다.
/// </summary>
public sealed class MainMenuIntro : MonoBehaviour
{
    private const string MainMenuSceneName = "MainMenu";
    private const string TitleText = "OpenKitchen";
    private const string BadgeText = "외식업";

    private static bool decided;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState() => decided = false;

    /// <summary>첫 씬을 불러온 직후 한 번 불린다. 첫 씬이 메인메뉴일 때만 인트로를 만든다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartIfFirstSceneIsMainMenu()
    {
        if (decided) return;
        decided = true; // 이후 씬을 오가도 다시 재생하지 않는다.
        if (SceneManager.GetActiveScene().name != MainMenuSceneName) return;
        new GameObject("MainMenuIntro").AddComponent<MainMenuIntro>();
    }

    private sealed class DroppingButton
    {
        public RectTransform Rect;
        public Vector2 Home;
        public CanvasGroup Group;
        public bool AddedGroup;
    }

    private MainMenuIntroSettings settings;
    private TMP_Text title;
    private TMP_Text badge;
    private RectTransform layer;
    private Image background;
    private bool clicked;

    private Transform titleParent;
    private int titleSiblingIndex;
    private Vector2 titleAnchored;
    private Vector3 titleScale;
    private Color titleColor;
    private bool titleRaycast;
    private Vector3 badgeScale;
    private Color badgeColor;
    private readonly List<DroppingButton> buttons = new List<DroppingButton>();

    private static Sprite dustSprite;

    private void Awake()
    {
        settings = MainMenuIntroSettings.Load();
        foreach (TMP_Text text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string value = text.text != null ? text.text.Trim() : string.Empty;
            if (title == null && value == TitleText) title = text;
            else if (badge == null && value == BadgeText) badge = text;
        }

        if (title == null || title.canvas == null)
        {
            Destroy(gameObject);
            return;
        }

        // 첫 화면부터 메뉴가 보이지 않게 어두운 판을 바로 깐다. 클릭을 받고 뒤의 버튼은 못 누르게 막는다.
        Canvas canvas = title.canvas.rootCanvas;
        layer = new GameObject("IntroLayer", typeof(RectTransform)).GetComponent<RectTransform>();
        layer.SetParent(canvas.transform, false);
        Stretch(layer);
        layer.SetAsLastSibling();

        background = new GameObject("IntroBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
            .GetComponent<Image>();
        background.rectTransform.SetParent(layer, false);
        Stretch(background.rectTransform);
        // 캔버스는 화면 위아래를 겨우 덮을 만큼이라(16:9 기준 위아래 2%), 화면 비율이 달라도 가장자리까지
        // 어둡고 어디를 눌러도 클릭이 되도록 판을 캔버스 바깥으로 캔버스 크기만큼씩 더 넓힌다.
        Vector2 canvasSize = layer.rect.size;
        background.rectTransform.offsetMin = -canvasSize;
        background.rectTransform.offsetMax = canvasSize;
        background.color = settings.backgroundColor;
        // VR(2026-11-29): 인트로 동안 현실(패스스루)도 인트로 배경색으로 가렸다가 배경이 걷히는 만큼 드러냅니다(MainMenuVrLayout).
        MainMenuVrLayout.IntroColor = settings.backgroundColor;
        MainMenuVrLayout.IntroDarkness = 1f;
        Button click = background.gameObject.AddComponent<Button>();
        click.transition = Selectable.Transition.None;
        click.onClick.AddListener(() => clicked = true);
    }

    private void OnDestroy()
    {
        // 인트로가 중간에 끝나도(씬 이동 등) VR 에서 현실이 검게 가려진 채 남지 않게 합니다.
        MainMenuVrLayout.IntroDarkness = 0f;
    }

    private IEnumerator Start()
    {
        if (layer == null) yield break;
        PrepareTitle();
        PrepareBadge();
        PrepareButtons();

        // 1. 가운데에서 흰 제목이 페이드인
        Vector3 home = title.rectTransform.localPosition;
        Vector3 center = new Vector3(layer.rect.center.x, layer.rect.center.y, home.z);
        Vector3 homeScale = title.rectTransform.localScale;
        Vector3 introScale = homeScale * settings.introTitleScale;
        title.rectTransform.localPosition = center;
        title.rectTransform.localScale = introScale;
        Color white = settings.introTitleColor;

        // 씬을 막 불러온 직후에는 로딩(XR 초기화 등)으로 몇 프레임이 길게 멈춘다.
        // 그 사이에 페이드인을 시작하면 멈춘 시간까지 지나간 것으로 쳐서 한 번에 끝나 버리므로,
        // 프레임이 안정된 뒤 어두운 화면을 잠깐 보여 주고 시작한다.
        yield return WaitUntilFramesSettle();
        if (settings.fadeInDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(settings.fadeInDelaySeconds);

        yield return Animate(settings.fadeInSeconds, t =>
        {
            Color c = white;
            c.a = white.a * Mathf.Clamp01(settings.fadeInCurve.Evaluate(t));
            title.color = c;
        });

        // 클릭을 기다린다(건너뛰기 없음). 그동안 제목 아래에 안내가 숨쉬듯 깜빡인다.
        TMP_Text hint = CreateHint(center);
        float waited = 0f;
        while (!clicked)
        {
            waited += Time.unscaledDeltaTime;
            if (hint != null) hint.alpha = HintAlpha(waited);
            yield return null;
        }
        background.raycastTarget = false;
        if (hint != null) StartCoroutine(FadeOutHint(hint));

        // 2. 배경이 걷히며 제목이 제자리로, 흰색 → 원래 색. 이동이 어느 정도 진행되면 버튼이 떨어지기 시작한다.
        bool buttonsStarted = false;
        Coroutine dropping = null;
        yield return Animate(settings.moveSeconds, t =>
        {
            float p = settings.moveCurve.Evaluate(t);
            title.rectTransform.localPosition = Vector3.LerpUnclamped(center, home, p);
            title.rectTransform.localScale = Vector3.LerpUnclamped(introScale, homeScale, p);
            title.color = Color.Lerp(white, titleColor, t);
            Color bg = settings.backgroundColor;
            float remain = 1f - Mathf.Clamp01(settings.backgroundFadeCurve.Evaluate(t));
            bg.a *= remain;
            background.color = bg;
            MainMenuVrLayout.IntroDarkness = remain;
            if (!buttonsStarted && t >= settings.buttonsStartAt)
            {
                buttonsStarted = true;
                dropping = StartCoroutine(DropButtons());
            }
        });
        RestoreTitle();
        background.enabled = false;
        MainMenuVrLayout.IntroDarkness = 0f;
        if (!buttonsStarted) dropping = StartCoroutine(DropButtons());
        yield return dropping;

        // 4. 외식업 도장 쿵 + 먼지
        if (badge != null) yield return Stamp();

        Destroy(layer.gameObject);
        Destroy(gameObject);
    }

    /// <summary>제목 아래에 "아무 곳이나 누르세요" 안내를 만든다. 처음엔 투명.</summary>
    private TMP_Text CreateHint(Vector3 center)
    {
        if (string.IsNullOrEmpty(settings.hintText)) return null;
        TextMeshProUGUI hint = new GameObject("IntroHint", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        hint.rectTransform.SetParent(layer, false);
        hint.rectTransform.sizeDelta = new Vector2(1000f, settings.hintFontSize * 2f);
        hint.rectTransform.localPosition = new Vector3(center.x, center.y - settings.hintOffsetY, center.z);
        // 제목/외식업이 쓰는 한글 글꼴을 그대로 쓴다.
        TMP_FontAsset font = badge != null && badge.font != null ? badge.font : title.font;
        if (font != null) hint.font = font;
        hint.text = settings.hintText;
        hint.fontSize = settings.hintFontSize;
        hint.alignment = TextAlignmentOptions.Center;
        hint.textWrappingMode = TextWrappingModes.NoWrap;
        hint.raycastTarget = false;
        hint.color = settings.hintColor;
        hint.alpha = 0f;
        return hint;
    }

    /// <summary>기다린 시간에 따른 안내 진하기: 잠깐 쉬었다 나타난 뒤 진함 ↔ 흐림을 오간다.</summary>
    private float HintAlpha(float waited)
    {
        float baseAlpha = settings.hintColor.a;
        float t = waited - settings.hintDelaySeconds;
        if (t <= 0f) return 0f;
        float fade = settings.hintFadeInSeconds > 0f ? Mathf.Clamp01(t / settings.hintFadeInSeconds) : 1f;
        float pulse = 1f;
        if (settings.hintPulseSeconds > 0f && t > settings.hintFadeInSeconds)
        {
            float phase = (t - settings.hintFadeInSeconds) / settings.hintPulseSeconds;
            float wave = 0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f); // 1 → 0 → 1
            pulse = Mathf.Lerp(settings.hintPulseMin, 1f, wave);
        }
        return baseAlpha * fade * pulse;
    }

    private IEnumerator FadeOutHint(TMP_Text hint)
    {
        float from = hint.alpha;
        yield return Animate(settings.hintFadeOutSeconds, t => { if (hint != null) hint.alpha = from * (1f - t); });
        if (hint != null) Destroy(hint.gameObject);
    }

    private void PrepareTitle()
    {
        RectTransform rect = title.rectTransform;
        titleParent = rect.parent;
        titleSiblingIndex = rect.GetSiblingIndex();
        titleAnchored = rect.anchoredPosition;
        titleScale = rect.localScale;
        titleColor = title.color;
        // 어두운 판 위에 보이도록 잠깐 인트로 층으로 옮긴다(화면 위치는 그대로).
        rect.SetParent(layer, true);
        // 제목 위를 눌러도 뒤의 클릭 판이 받도록 잠깐 클릭을 끈다.
        titleRaycast = title.raycastTarget;
        title.raycastTarget = false;
        Color c = settings.introTitleColor;
        c.a = 0f;
        title.color = c;
    }

    private void RestoreTitle()
    {
        RectTransform rect = title.rectTransform;
        rect.SetParent(titleParent, true);
        rect.SetSiblingIndex(titleSiblingIndex);
        rect.anchoredPosition = titleAnchored;
        rect.localScale = titleScale;
        title.color = titleColor;
        title.raycastTarget = titleRaycast;
    }

    private void PrepareBadge()
    {
        if (badge == null) return;
        badgeScale = badge.rectTransform.localScale;
        badgeColor = badge.color;
        Color hidden = badgeColor;
        hidden.a = 0f;
        badge.color = hidden;
    }

    private void PrepareButtons()
    {
        Transform panel = titleParent;
        if (panel == null) return;
        foreach (Button button in panel.GetComponentsInChildren<Button>(false))
        {
            RectTransform rect = button.transform as RectTransform;
            if (rect == null) continue;
            CanvasGroup group = button.GetComponent<CanvasGroup>();
            bool added = group == null;
            if (added) group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            // 제자리(Home)는 떨어지기 시작할 때 읽는다. 첫 프레임에는 레이아웃 그룹(예: Footer)이
            // 아직 자리를 계산하지 않아 0,0으로 읽혀서, 그 자리로 되돌리면 버튼이 사라졌다.
            buttons.Add(new DroppingButton { Rect = rect, Group = group, AddedGroup = added });
        }
        // 화면 위쪽 버튼부터 차례로 떨어진다.
        buttons.Sort((a, b) => b.Rect.position.y.CompareTo(a.Rect.position.y));
    }

    // 3. 버튼이 위에서 떨어져 탄성 있게 자리 잡는다.
    private IEnumerator DropButtons()
    {
        var running = new List<Coroutine>();
        for (int i = 0; i < buttons.Count; i++)
        {
            running.Add(StartCoroutine(DropButton(buttons[i])));
            if (settings.buttonStaggerSeconds > 0f)
                yield return new WaitForSecondsRealtime(settings.buttonStaggerSeconds);
        }
        foreach (Coroutine coroutine in running)
            yield return coroutine;
    }

    private IEnumerator DropButton(DroppingButton button)
    {
        if (button.Rect.parent is RectTransform parent && parent.GetComponent<LayoutGroup>() != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
        button.Home = button.Rect.anchoredPosition;
        Vector2 from = button.Home + new Vector2(0f, settings.buttonDropHeight);
        yield return Animate(settings.buttonDropSeconds, t =>
        {
            float p = settings.buttonDropCurve.Evaluate(t);
            button.Rect.anchoredPosition = Vector2.LerpUnclamped(from, button.Home, p);
            button.Group.alpha = Mathf.Clamp01(t / 0.35f);
        });
        button.Rect.anchoredPosition = button.Home;
        button.Group.alpha = 1f;
        if (button.AddedGroup) Destroy(button.Group);
        // 레이아웃 그룹이 있으면 원래 계산대로 다시 자리 잡게 한다.
        if (button.Rect.parent is RectTransform layoutParent && layoutParent.GetComponent<LayoutGroup>() != null)
            LayoutRebuilder.MarkLayoutForRebuild(layoutParent);
    }

    private IEnumerator Stamp()
    {
        RectTransform rect = badge.rectTransform;
        Vector3 big = badgeScale * settings.stampStartScale;
        bool impacted = false;
        yield return Animate(settings.stampSeconds, t =>
        {
            float p = settings.stampCurve.Evaluate(t);
            rect.localScale = Vector3.LerpUnclamped(big, badgeScale, p);
            Color c = badgeColor;
            c.a = badgeColor.a * Mathf.Clamp01(t / Mathf.Max(0.01f, settings.stampImpactAt));
            badge.color = c;
            if (!impacted && t >= settings.stampImpactAt)
            {
                impacted = true;
                if (AudioManager.Instance != null) AudioManager.Instance.PlayIntroStamp(settings.stampVolume);
                StartCoroutine(Dust());
            }
        });
        rect.localScale = badgeScale;
        badge.color = badgeColor;
        // 먼지가 다 사라질 때까지 기다린다.
        yield return new WaitForSecondsRealtime(settings.dustSeconds);
    }

    /// <summary>도장 아래에서 작은 먼지 점들이 옆·아래로 퍼지며 사라진다.</summary>
    private IEnumerator Dust()
    {
        RectTransform badgeRect = badge.rectTransform;
        Vector3 bottom = layer.InverseTransformPoint(
            badgeRect.TransformPoint(new Vector3(badgeRect.rect.center.x, badgeRect.rect.yMin, 0f)));
        var dots = new List<(RectTransform rect, Image image, Vector2 to)>();
        for (int i = 0; i < settings.dustCount; i++)
        {
            Image dot = new GameObject("IntroDust", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
                .GetComponent<Image>();
            dot.rectTransform.SetParent(layer, false);
            dot.sprite = DustSprite();
            dot.color = settings.dustColor;
            dot.raycastTarget = false;
            float size = settings.dustSize * Random.Range(0.6f, 1.3f);
            dot.rectTransform.sizeDelta = new Vector2(size, size);
            dot.rectTransform.localPosition = bottom;
            // 좌우와 살짝 위로 퍼진다(바닥에 쿵 찍혀 옆으로 튀는 느낌).
            float angle = Random.Range(-25f, 205f) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.45f);
            dots.Add((dot.rectTransform, dot, (Vector2)bottom + direction * settings.dustDistance * Random.Range(0.5f, 1f)));
        }

        Vector2 start = bottom;
        yield return Animate(settings.dustSeconds, t =>
        {
            float ease = 1f - (1f - t) * (1f - t);
            foreach (var dot in dots)
            {
                dot.rect.localPosition = Vector2.Lerp(start, dot.to, ease);
                dot.rect.localScale = Vector3.one * (1f + ease * 0.6f);
                Color c = settings.dustColor;
                c.a *= 1f - t;
                dot.image.color = c;
            }
        });
        foreach (var dot in dots)
            if (dot.rect != null) Destroy(dot.rect.gameObject);
    }

    // 한 프레임이 이보다 오래 걸려도 애니메이션은 이만큼만 진행한다(멈칫한 프레임에 동작이 건너뛰어지지 않게).
    private const float MaxStepSeconds = 1f / 30f;
    // 이보다 짧은 프레임이 연달아 이어지면 로딩이 끝난 것으로 본다.
    private const float SettledFrameSeconds = 1f / 20f;
    private const int SettledFrameCount = 5;
    private const float SettleTimeoutSeconds = 3f;

    /// <summary>프레임 시간이 안정될 때까지(또는 최대 3초) 기다린다.</summary>
    private static IEnumerator WaitUntilFramesSettle()
    {
        int smooth = 0;
        float waited = 0f;
        while (smooth < SettledFrameCount && waited < SettleTimeoutSeconds)
        {
            yield return null;
            float dt = Time.unscaledDeltaTime;
            waited += dt;
            smooth = dt < SettledFrameSeconds ? smooth + 1 : 0;
        }
    }

    /// <summary>시간 동안 0→1로 진행하며 매 프레임 step을 부른다. 마지막에는 1로 한 번 더 부른다.</summary>
    private static IEnumerator Animate(float seconds, System.Action<float> step)
    {
        if (seconds <= 0f)
        {
            step(1f);
            yield break;
        }
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            step(Mathf.Clamp01(elapsed / seconds));
            yield return null;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxStepSeconds);
        }
        step(1f);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>가장자리가 부드러운 둥근 점 그림.</summary>
    private static Sprite DustSprite()
    {
        if (dustSprite != null) return dustSprite;
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "IntroDust",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        Color32[] pixels = new Color32[size * size];
        float radius = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius)) / radius;
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        dustSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        dustSprite.hideFlags = HideFlags.HideAndDontSave;
        return dustSprite;
    }
}
