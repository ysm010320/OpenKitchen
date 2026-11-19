using TMPro;
using UnityEngine;

/// <summary>
/// 씬을 넘어갈 때 보여 주는 로딩 화면의 사진·문구·시간. Resources/LoadingScreenSettings 에셋을
/// 인스펙터에서 고치면 다음 로딩부터 바로 반영됩니다.
/// 문구 파일은 한 줄에 문구 하나씩 적습니다(빈 줄은 무시).
/// </summary>
[CreateAssetMenu(fileName = "LoadingScreenSettings", menuName = "Block-Block/로딩 화면 설정")]
public sealed class LoadingScreenSettings : ScriptableObject
{
    [Header("내용")]
    [Tooltip("시뮬레이션으로 넘어갈 때 번갈아 보여 줄 사진들(화면을 꽉 채우도록 잘려서 나옵니다)")]
    public Texture2D[] photos;
    [Tooltip("결과 보고서로 넘어갈 때 번갈아 보여 줄 사진들")]
    public Texture2D[] resultPhotos;
    [Tooltip("시뮬레이션으로 넘어갈 때 나오는 문구(한 줄에 하나)")]
    public TextAsset simulationPhrases;
    [Tooltip("결과 보고서로 넘어갈 때 나오는 문구(한 줄에 하나)")]
    public TextAsset resultPhrases;
    [Tooltip("제목과 문구에 쓸 폰트. 비우면 TMP 기본 폰트")]
    public TMP_FontAsset font;

    [Header("제목")]
    public string titleText = "OpenKitchen";
    public float titleFontSize = 160f;
    public Color backgroundColor = new Color(0.04f, 0.05f, 0.07f, 1f);

    [Header("사진")]
    [Tooltip("검은 화면에서 첫 사진이 밝아지는 시간(초)")]
    public float firstPhotoFadeSeconds = 0.3f;
    [Tooltip("사진 한 장을 보여 주는 시간(초, 넘김 시간 포함)")]
    public float photoSeconds = 3f;
    [Tooltip("다음 사진으로 겹쳐 넘어가는 시간(초)")]
    public float photoCrossfadeSeconds = 0.8f;
    [Tooltip("글씨가 잘 보이도록 사진 위에 덮는 어둡기(0이면 사진 그대로)")]
    [Range(0f, 1f)] public float photoDim = 0.3f;

    [Header("문구 (왼쪽 아래)")]
    public float phraseFontSize = 34f;
    public Color phraseColor = Color.white;
    [Tooltip("화면 왼쪽·아래 가장자리에서 떨어진 거리(캔버스 단위)")]
    public Vector2 phraseMargin = new Vector2(48f, 38f);
    [Tooltip("문구 하나를 보여 주는 시간(초)")]
    public float phraseSeconds = 1.6f;
    [Tooltip("문구가 바뀔 때 사라졌다 나타나는 시간(초)")]
    public float phraseFadeSeconds = 0.2f;

    [Header("시작과 끝")]
    [Tooltip("로딩이 빨리 끝나도 이 시간(초)만큼은 로딩 화면을 보여 줍니다")]
    public float minimumSeconds = 2f;
    [Tooltip("새 씬이 뜬 뒤 로딩 화면이 사라지는 시간(초)")]
    public float fadeOutSeconds = 0.4f;

    private static LoadingScreenSettings cached;

    /// <summary>Resources에 에셋이 있으면 그것을, 없으면 기본값으로 만든 설정을 씁니다.</summary>
    public static LoadingScreenSettings Load()
    {
        if (cached != null) return cached;
        cached = Resources.Load<LoadingScreenSettings>("LoadingScreenSettings");
        if (cached == null) cached = CreateInstance<LoadingScreenSettings>();
        return cached;
    }
}
