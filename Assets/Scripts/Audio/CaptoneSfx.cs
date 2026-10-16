using UnityEngine;

/// <summary>
/// CaptoneUI/Sounds에 모아 둔 게임 효과음 클립 참조.
/// AudioManager가 Resources.Load로 이 에셋을 읽어 재생합니다.
/// </summary>
[CreateAssetMenu(fileName = "CaptoneSfx", menuName = "Audio/Captone Sfx")]
public sealed class CaptoneSfx : ScriptableObject
{
    public AudioClip clickSound;
    public AudioClip resultScene;
    public AudioClip complaintTriggered;
    public AudioClip complaintFailed;
    public AudioClip guestOrder;
    public AudioClip delayExit;
    public AudioClip footstepFemale;
    public AudioClip footstepMale;
}
