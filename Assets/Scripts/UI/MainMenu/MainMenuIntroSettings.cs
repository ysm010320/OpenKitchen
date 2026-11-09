using UnityEngine;

/// <summary>
/// 메인메뉴 인트로의 시간과 움직임 곡선. Resources/MainMenuIntroSettings 에셋을 인스펙터에서 고치면
/// 다음 실행부터 바로 반영됩니다(플레이 중에 고쳐도 다음 단계부터 적용).
/// 곡선의 가로축은 0~1(그 단계의 진행), 세로축은 0~1(처음 상태 → 끝 상태)입니다.
/// 1을 넘는 부분은 "목표를 지나쳤다가 돌아오는" 탄성입니다.
/// </summary>
[CreateAssetMenu(fileName = "MainMenuIntroSettings", menuName = "Block-Block/메인메뉴 인트로 설정")]
public sealed class MainMenuIntroSettings : ScriptableObject
{
    [Header("1. 제목 페이드인 (어두운 배경, 흰 글씨)")]
    [Tooltip("로딩이 끝난 뒤 어두운 화면만 보여 주는 시간(초). 이후 제목이 나타나기 시작")]
    public float fadeInDelaySeconds = 0.3f;
    [Tooltip("제목이 나타나는 시간(초)")]
    public float fadeInSeconds = 0.8f;
    public AnimationCurve fadeInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("가운데에 나타날 때 제목 크기(제자리 크기의 몇 배)")]
    public float introTitleScale = 1.6f;
    public Color backgroundColor = new Color(0.04f, 0.05f, 0.07f, 1f);
    public Color introTitleColor = Color.white;

    [Header("1-1. 클릭 안내 문구 (제목 아래, 클릭을 기다리는 동안 숨쉬듯 깜빡임)")]
    public string hintText = "아무 곳이나 누르세요";
    public Color hintColor = new Color(1f, 1f, 1f, 0.75f);
    public float hintFontSize = 34f;
    [Tooltip("화면 가운데에서 아래로 얼마나 떨어질지(캔버스 단위)")]
    public float hintOffsetY = 300f;
    [Tooltip("제목이 다 나타난 뒤 안내가 나타나기까지 기다리는 시간(초)")]
    public float hintDelaySeconds = 0.4f;
    public float hintFadeInSeconds = 0.5f;
    [Tooltip("한 번 흐려졌다 다시 진해지는 데 걸리는 시간(초)")]
    public float hintPulseSeconds = 1.6f;
    [Tooltip("깜빡일 때 가장 흐린 정도(0~1, 원래 진하기의 몇 배)")]
    [Range(0f, 1f)] public float hintPulseMin = 0.35f;
    [Tooltip("클릭하면 안내가 사라지는 시간(초)")]
    public float hintFadeOutSeconds = 0.2f;

    [Header("2. 클릭하면 제목이 제자리로 (배경이 걷히고 검은 글씨로)")]
    public float moveSeconds = 0.9f;
    public AnimationCurve moveCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(0.75f, 1.03f, 0.6f, 0.6f),
        new Keyframe(1f, 1f, 0f, 0f));
    public AnimationCurve backgroundFadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("3. 메뉴 버튼들이 위에서 떨어짐")]
    [Tooltip("제목 이동이 이만큼(0~1) 진행됐을 때 버튼이 떨어지기 시작")]
    [Range(0f, 1f)] public float buttonsStartAt = 0.7f;
    public float buttonDropSeconds = 0.55f;
    [Tooltip("버튼마다 떨어지기 시작하는 간격(초)")]
    public float buttonStaggerSeconds = 0.07f;
    [Tooltip("떨어지기 시작하는 높이(캔버스 단위)")]
    public float buttonDropHeight = 140f;
    public AnimationCurve buttonDropCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 2.5f),
        new Keyframe(0.6f, 1.06f, 0f, 0f),
        new Keyframe(0.82f, 0.98f, 0f, 0f),
        new Keyframe(1f, 1f, 0f, 0f));

    [Header("4. 외식업 도장 쿵 + 먼지")]
    public float stampSeconds = 0.3f;
    [Tooltip("도장이 떨어지기 시작할 때 크기(제자리 크기의 몇 배)")]
    public float stampStartScale = 2.4f;
    public AnimationCurve stampCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(0.55f, 1.08f, 0f, 0f),
        new Keyframe(0.78f, 0.97f, 0f, 0f),
        new Keyframe(1f, 1f, 0f, 0f));
    [Tooltip("도장 소리 크기(원래 소리의 몇 배)")]
    public float stampVolume = 3f;
    [Tooltip("도장이 닿는 순간(0~1). 이때 먼지가 일어난다")]
    [Range(0f, 1f)] public float stampImpactAt = 0.5f;
    public float dustSeconds = 0.1f;
    public int dustCount = 10;
    [Tooltip("먼지가 퍼지는 거리(캔버스 단위)")]
    public float dustDistance = 45f;
    public float dustSize = 9f;
    public Color dustColor = new Color(0.55f, 0.55f, 0.58f, 0.8f);

    private static MainMenuIntroSettings cached;

    /// <summary>Resources에 에셋이 있으면 그것을, 없으면 기본값으로 만든 설정을 씁니다.</summary>
    public static MainMenuIntroSettings Load()
    {
        if (cached != null) return cached;
        cached = Resources.Load<MainMenuIntroSettings>("MainMenuIntroSettings");
        if (cached == null) cached = CreateInstance<MainMenuIntroSettings>();
        return cached;
    }
}
