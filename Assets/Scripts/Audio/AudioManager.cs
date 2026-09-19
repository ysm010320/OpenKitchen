using UnityEngine;

/// <summary>
/// 프로젝트 전역 효과음 재생 싱글톤.
///
/// 주요 기능
/// - 씬 진입 시점에 자동 생성되어 씬 전환 간 유지
/// - 불만 발생/실패, ResultScene 진입, 버튼 클릭, 손님 주문 발생 효과음 재생
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private AudioSource source;

    private AudioClip complaintTriggeredClip;
    private AudioClip complaintFailedClip;
    private AudioClip resultSceneClip;
    private AudioClip buttonClickClip;
    private AudioClip guestOrderClip;
    private AudioClip footstepFemaleClip;
    private AudioClip footstepMaleClip;
    private AudioClip generalDelayExitClip;

    [Header("발소리 볼륨")]
    [Range(0f, 1f)]
    public float footstepVolume = 0.78f;

    /// <summary>
    /// RuntimeInitializeOnLoadMethod는 게임 시작 시(또는 Editor에서 임의의
    /// 씬을 바로 Play 했을 때) 딱 한 번만 실행되므로, 어떤 씬에서 시작하든
    /// AudioManager가 항상 존재하도록 보장합니다.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        GameObject go = new GameObject("AudioManager");
        Instance = go.AddComponent<AudioManager>();
        DontDestroyOnLoad(go);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        complaintTriggeredClip = Resources.Load<AudioClip>("Sfx/DM-CGS-24");
        complaintFailedClip = Resources.Load<AudioClip>("Sfx/DM-CGS-27");
        resultSceneClip = Resources.Load<AudioClip>("Sfx/DM-CGS-12");
        buttonClickClip = Resources.Load<AudioClip>("Sfx/DM-CGS-01");
        guestOrderClip = Resources.Load<AudioClip>("Sfx/DM-CGS-28");
        footstepFemaleClip = Resources.Load<AudioClip>("Sfx/Footsteps_Wood_Walk_02");
        footstepMaleClip = Resources.Load<AudioClip>("Sfx/Footsteps_Wood_Walk_05");
        generalDelayExitClip = Resources.Load<AudioClip>("Sfx/DM-CGS-25");
    }

    public void PlayComplaintTriggered()
    {
        PlayClip(complaintTriggeredClip);
    }

    public void PlayComplaintFailed()
    {
        PlayClip(complaintFailedClip);
    }

    public void PlayResultScene()
    {
        PlayClip(resultSceneClip);
    }

    public void PlayButtonClick()
    {
        PlayClip(buttonClickClip);
    }

    public void PlayGuestOrder()
    {
        PlayClip(guestOrderClip);
    }

    /// <summary>
    /// 돌발상황이 아니라 일반 서빙 지연으로 손님이 화가 나서 자리를 뜰 때 재생합니다.
    /// </summary>
    public void PlayGeneralDelayExit()
    {
        PlayClip(generalDelayExitClip);
    }

    /// <summary>
    /// 손님이 걷는 위치에서 성별에 맞는 발소리를 3D로 재생합니다.
    /// 여러 손님이 동시에 걸을 수 있어 임시 오브젝트로 3D 재생 후 자동 정리되는
    /// PlayClipAtPoint를 사용합니다 (공용 2D 소스와 달리 위치별 감쇠가 적용됨).
    /// </summary>
    public void PlayFootstep(bool isFemale, Vector3 position)
    {
        AudioClip clip = isFemale ? footstepFemaleClip : footstepMaleClip;
        if (clip == null) return;
        AudioSource.PlayClipAtPoint(clip, position, footstepVolume);
    }

    private void PlayClip(AudioClip clip)
    {
        if (clip == null) return;
        source.PlayOneShot(clip);
    }
}
