using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 씬을 비동기로 불러오는 동안 화면 전체를 덮는 로딩 화면.
/// 1. 어두운 배경 가운데에 OpenKitchen 제목이 뜬다.
/// 2. 배경만 0.3초 만에 첫 사진으로 밝아지고, 이후 사진들이 겹치며 넘어간다.
/// 3. 왼쪽 아래에 재밌는 문구가 바뀌어 가며 나온다(시뮬레이션/결과 보고서마다 다른 목록).
/// 4. 새 씬이 다 뜨면 로딩 화면이 사라진다.
/// 사용: LoadingScreen.LoadScene("VRSimulationScene", LoadingScreen.Kind.Simulation);
/// </summary>
public sealed class LoadingScreen : MonoBehaviour
{
    public enum Kind
    {
        Simulation,
        Result
    }

    private const int SortingOrder = 32000;
    // XR 구성이 끝났다는 신호가 안 오더라도 이 시간(초)이 지나면 로딩 화면을 걷는다.
    private const float ConfigureTimeoutSeconds = 15f;

    private static LoadingScreen active;

    private LoadingScreenSettings settings;
    private CanvasGroup rootGroup;
    private RawImage[] photoLayers;
    private Image dim;
    private TextMeshProUGUI phrase;
    private string[] phrases;
    private string sceneName;
    private bool done;
    private bool holdHeavyWork = true;

    /// <summary>로딩 화면이 떠 있는 동안 true. 시뮬레이션은 이게 false가 된 뒤에 시작한다.</summary>
    public static bool IsShowing => active != null;

    /// <summary>
    /// 새 씬에서 XR 켜기처럼 화면을 오래 멈추는 일을 아직 시작하면 안 되면 true.
    /// 로딩 화면이 다음 사진으로 다 넘어간 뒤 false로 바꿔서, 멈춘 동안 새 사진이 보이게 한다.
    /// </summary>
    public static bool HoldsHeavyWork => active != null && active.holdHeavyWork;

    /// <summary>이미 로딩 중이면 무시합니다.</summary>
    public static void LoadScene(string sceneName, Kind kind)
    {
        if (active != null) return;

        GameObject host = new GameObject("LoadingScreen");
        DontDestroyOnLoad(host);
        active = host.AddComponent<LoadingScreen>();
        active.Begin(sceneName, kind);
    }

    private void OnDestroy()
    {
        if (active == this) active = null;
    }

    private void Begin(string targetScene, Kind kind)
    {
        settings = LoadingScreenSettings.Load();
        sceneName = targetScene;
        phrases = ReadPhrases(kind == Kind.Simulation ? settings.simulationPhrases : settings.resultPhrases);
        BuildUi();
        StartCoroutine(Run());
    }

    // ───────────────────────── 흐름 ─────────────────────────
    //
    // 씬 읽기 시작, 새 씬 켜기, XR 켜기는 Unity 메인 스레드를 몇 초씩 통째로 멈춘다.
    // 멈춘 동안에는 화면을 새로 그릴 수 없어서 마지막으로 그린 장면이 그대로 남는다.
    // 그래서 (1) 사진·문구 교체는 "실제 시간"으로 재서 멈춤이 끝나면 바로 다음 장면으로 넘어가고,
    // (2) 무거운 단계 직전마다 사진·문구를 미리 바꿔 그려 두어 멈춘 동안에도 매번 다른 장면이 보이게 한다.

    private IEnumerator Run()
    {
        // 어두운 화면 + 제목이 먼저 한 번 그려지게 한 프레임 쉰다.
        yield return null;

        float started = Time.unscaledTime;
        StartSlideshow();

        // 씬 읽기를 시작하면 처음 몇 프레임이 멈칫해서, 첫 사진이 밝아지는 모습이 묻힌다.
        // 그래서 첫 사진이 다 밝아진 걸 보여 준 다음에 읽기를 시작한다.
        yield return WaitUnscaled(settings.firstPhotoFadeSeconds + 0.1f);

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            Debug.LogError($"[LoadingScreen] '{sceneName}' 씬을 불러올 수 없습니다.");
            Destroy(gameObject);
            yield break;
        }
        op.allowSceneActivation = false;

        // 다 읽었고(0.9) 최소 시간도 지났으면 새 씬을 켠다.
        while (op.progress < 0.9f || Time.unscaledTime - started < settings.minimumSeconds)
            yield return null;

        // 새 씬을 켜는 동안 멈추니, 그 전에 다음 장면으로 다 넘어가 둔다.
        yield return CrossfadeToNext();
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;

        // 새 씬에서 XR 켜기와 UI 구성(HybridVRUIBootstrap)이 끝날 때까지 덮어 둔다.
        // XR을 켜는 동안에도 멈추므로, 그 전에 또 다음 장면으로 넘어간 뒤에 XR을 켜게 한다.
        yield return CrossfadeToNext();
        holdHeavyWork = false;
        float waitStarted = Time.unscaledTime;
        while (!HybridVRUIBootstrap.IsSceneConfigured &&
               Time.unscaledTime - waitStarted < ConfigureTimeoutSeconds)
            yield return null;
        // 새 씬의 첫 화면이 실제로 그려질 때까지 한 번 더 쉰다.
        yield return null;
        yield return null;

        done = true;
        float fade = Mathf.Max(0.01f, settings.fadeOutSeconds);
        for (float t = 0f; t < fade; t += FrameTime)
        {
            rootGroup.alpha = 1f - t / fade;
            yield return null;
        }
        Destroy(gameObject);
    }

    // ───────────────────────── 사진·문구 넘기기 ─────────────────────────

    private readonly List<Texture2D> photoList = new List<Texture2D>();
    private int photoIndex;
    private int frontLayer;
    private int backLayer = -1;          // 겹쳐 나타나는 중인 칸(-1이면 넘기는 중 아님)
    private float photoFade;             // 0~1, 넘기기 진행
    private float photoFadeSeconds;
    private float nextPhotoAt;
    private int lastPhrase = -1;
    private float phraseShownAt;
    private bool slideshowStarted;

    private void StartSlideshow()
    {
        if (settings.photos != null)
        {
            foreach (Texture2D photo in settings.photos)
                if (photo != null) photoList.Add(photo);
        }
        Shuffle(photoList);

        // 첫 사진은 검은 화면에서 0.3초 만에 밝아진다(빈 칸에서 겹쳐 나타나는 것과 같다).
        frontLayer = 1;
        photoIndex = -1;
        if (photoList.Count > 0) BeginPhotoFade(settings.firstPhotoFadeSeconds);
        PickPhrase();
        slideshowStarted = true;
    }

    private void Update()
    {
        if (!slideshowStarted || done) return;
        float now = Time.unscaledTime;

        // 사진: 넘기는 중이면 이어서, 아니면 때가 됐을 때(멈춤이 끝난 직후 포함) 다음 사진으로.
        if (backLayer >= 0)
        {
            photoFade += FrameTime / Mathf.Max(0.01f, photoFadeSeconds);
            SetAlpha(photoLayers[backLayer], Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(photoFade)));
            if (photoFade >= 1f) FinishPhotoFade();
        }
        else if (photoList.Count > 1 && now >= nextPhotoAt)
        {
            BeginPhotoFade(settings.photoCrossfadeSeconds);
        }

        // 문구: 나타나고 → 머물고 → 사라진 뒤 다음 문구.
        float shown = now - phraseShownAt;
        float fadeSeconds = Mathf.Max(0.01f, settings.phraseFadeSeconds);
        float hideAt = Mathf.Max(fadeSeconds, settings.phraseSeconds - fadeSeconds);
        if (shown < hideAt)
        {
            phrase.alpha = Mathf.Min(phrase.alpha + FrameTime / fadeSeconds, 1f);
        }
        else
        {
            phrase.alpha = Mathf.Max(phrase.alpha - FrameTime / fadeSeconds, 0f);
            if (phrase.alpha <= 0f) PickPhrase();
        }
    }

    private void BeginPhotoFade(float seconds)
    {
        if (backLayer >= 0) FinishPhotoFade();
        photoIndex = (photoIndex + 1) % photoList.Count;
        backLayer = 1 - frontLayer;
        ShowPhoto(photoLayers[backLayer], photoList[photoIndex]);
        // 새 사진을 두 사진 칸 중 위쪽(배경 바로 위 두 번째 칸)에 두고 나타나게 한다.
        // 덮개·제목·문구는 그보다 위에 그대로 있다.
        photoLayers[backLayer].transform.SetSiblingIndex(2);
        SetAlpha(photoLayers[backLayer], 0f);
        photoFade = 0f;
        photoFadeSeconds = seconds;
    }

    private void FinishPhotoFade()
    {
        SetAlpha(photoLayers[backLayer], 1f);
        SetAlpha(photoLayers[frontLayer], 0f);
        frontLayer = backLayer;
        backLayer = -1;
        nextPhotoAt = Time.unscaledTime + Mathf.Max(0.1f, settings.photoSeconds - settings.photoCrossfadeSeconds);
    }

    private void PickPhrase()
    {
        phraseShownAt = Time.unscaledTime;
        if (phrases.Length == 0) return;
        int pick = Random.Range(0, phrases.Length);
        if (phrases.Length > 1 && pick == lastPhrase) pick = (pick + 1) % phrases.Length;
        lastPhrase = pick;
        phrase.text = phrases[pick];
    }

    /// <summary>
    /// 곧 화면이 오래 멈출 때 부른다. 다음 사진으로 평소처럼 겹쳐 넘어가고 문구도 바꾼 뒤,
    /// 다 넘어간 화면을 한 번 그린 다음에 돌아온다. 그래서 멈춘 동안 새 장면이 온전히 보인다.
    /// </summary>
    private IEnumerator CrossfadeToNext()
    {
        // 이미 넘기는 중이면(멈춤이 끝난 직후 등) 그 넘김을 끝까지 보여 주는 것으로 충분하다.
        if (backLayer < 0 && photoList.Count > 1) BeginPhotoFade(settings.photoCrossfadeSeconds);

        // 문구는 지금 것을 사라지게 하면 Update가 새 문구를 골라 나타나게 한다.
        float requested = Time.unscaledTime;
        phraseShownAt = requested - settings.phraseSeconds;

        while (backLayer >= 0 || phraseShownAt < requested || phrase.alpha < 1f)
            yield return null;
        yield return null;
    }

    // ───────────────────────── 화면 만들기 ─────────────────────────

    private void BuildUi()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        // 로딩 중 뒤쪽 UI가 눌리지 않게 클릭을 막는다.
        gameObject.AddComponent<GraphicRaycaster>();
        rootGroup = gameObject.AddComponent<CanvasGroup>();

        Image background = CreateGraphic<Image>("Background", transform);
        Stretch(background.rectTransform);
        background.color = settings.backgroundColor;
        background.raycastTarget = true;

        photoLayers = new RawImage[2];
        for (int i = 0; i < photoLayers.Length; i++)
        {
            RawImage layer = CreateGraphic<RawImage>("Photo" + (i + 1), transform);
            layer.raycastTarget = false;
            AspectRatioFitter fitter = layer.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            SetAlpha(layer, 0f);
            photoLayers[i] = layer;
        }

        dim = CreateGraphic<Image>("Dim", transform);
        Stretch(dim.rectTransform);
        // 검은 배경 위에서는 티가 안 나고, 사진이 밝아지면 글씨가 잘 보이게 살짝 어둡게 덮는다.
        dim.color = new Color(0f, 0f, 0f, settings.photoDim);
        dim.raycastTarget = false;

        TextMeshProUGUI title = CreateGraphic<TextMeshProUGUI>("Title", transform);
        Stretch(title.rectTransform);
        ApplyFont(title);
        title.text = settings.titleText;
        title.fontSize = settings.titleFontSize;
        title.fontStyle = FontStyles.Bold;
        title.alignment = TextAlignmentOptions.Center;
        title.color = Color.white;
        title.raycastTarget = false;

        phrase = CreateGraphic<TextMeshProUGUI>("Phrase", transform);
        RectTransform rect = phrase.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = settings.phraseMargin;
        rect.sizeDelta = new Vector2(1400f, settings.phraseFontSize * 1.6f);
        ApplyFont(phrase);
        phrase.fontSize = settings.phraseFontSize;
        phrase.alignment = TextAlignmentOptions.BottomLeft;
        phrase.textWrappingMode = TextWrappingModes.NoWrap;
        phrase.color = settings.phraseColor;
        phrase.alpha = 0f;
        phrase.raycastTarget = false;
    }

    private void ApplyFont(TMP_Text text)
    {
        if (settings.font != null) text.font = settings.font;
    }

    private static T CreateGraphic<T>(string name, Transform parent) where T : Graphic
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
        go.transform.SetParent(parent, false);
        return go.GetComponent<T>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void ShowPhoto(RawImage layer, Texture2D photo)
    {
        layer.texture = photo;
        AspectRatioFitter fitter = layer.GetComponent<AspectRatioFitter>();
        fitter.aspectRatio = photo.height > 0 ? (float)photo.width / photo.height : 16f / 9f;
    }

    // ───────────────────────── 보조 ─────────────────────────

    private static string[] ReadPhrases(TextAsset asset)
    {
        if (asset == null) return new string[0];
        List<string> lines = new List<string>();
        foreach (string raw in asset.text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length > 0) lines.Add(line);
        }
        return lines.ToArray();
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    /// <summary>
    /// 한 프레임 동안 흐른 시간. 씬을 켜거나 XR을 켜느라 화면이 몇 초 멈춘 뒤에도
    /// 애니메이션이 한 번에 건너뛰지 않고 이어서 움직이도록 한 프레임을 1/30초까지로 자른다.
    /// </summary>
    private static float FrameTime => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    private static IEnumerator WaitUnscaled(float seconds)
    {
        for (float t = 0f; t < seconds; t += FrameTime) yield return null;
    }
}
