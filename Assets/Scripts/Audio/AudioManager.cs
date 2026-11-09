using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 프로젝트 전역 효과음 재생 싱글톤.
///
/// 주요 기능
/// - 씬 진입 시점에 자동 생성되어 씬 전환 간 유지
/// - 불만 발생/실패, ResultScene 진입, 버튼 클릭, 손님 주문 발생 효과음 재생
/// - UI Button·드롭다운 열기/선택 클릭음을 씬/런타임 전역으로 연결
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private static bool sceneHooked;
    private int bindScanFrame;

    private AudioSource source;

    private AudioClip complaintTriggeredClip;
    private AudioClip complaintFailedClip;
    private AudioClip resultSceneClip;
    private AudioClip buttonClickClip;
    private AudioClip guestOrderClip;
    private AudioClip footstepFemaleClip;
    private AudioClip footstepMaleClip;
    private AudioClip generalDelayExitClip;
    private AudioClip introStampClip;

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
        if (Instance != null)
        {
            EnsureSceneHook();
            BindAllClickSfx();
            return;
        }

        GameObject go = new GameObject("AudioManager");
        Instance = go.AddComponent<AudioManager>();
        DontDestroyOnLoad(go);
        EnsureSceneHook();
        BindAllClickSfx();
    }

    private static void EnsureSceneHook()
    {
        if (sceneHooked) return;
        sceneHooked = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindAllClickSfx();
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

        CaptoneSfx captoneSfx = Resources.Load<CaptoneSfx>("CaptoneSfx");
        if (captoneSfx != null)
        {
            buttonClickClip = captoneSfx.clickSound;
            resultSceneClip = captoneSfx.resultScene;
            complaintTriggeredClip = captoneSfx.complaintTriggered;
            complaintFailedClip = captoneSfx.complaintFailed;
            guestOrderClip = captoneSfx.guestOrder;
            generalDelayExitClip = captoneSfx.delayExit;
            footstepFemaleClip = captoneSfx.footstepFemale;
            footstepMaleClip = captoneSfx.footstepMale;
            introStampClip = captoneSfx.introStamp;
        }

        EnsureSceneHook();
        BindAllClickSfx();
    }

    private void LateUpdate()
    {
        // 동적 Instantiate / RemoveAllListeners 이후에도 클릭음이 유지되도록 주기 스캔
        if ((++bindScanFrame % 20) != 0) return;
        BindAllClickSfx();
    }

    /// <summary>
    /// 단일 버튼에 클릭음을 연결합니다.
    /// RemoveAllListeners 이후 재호출로 다시 붙일 수 있게 Remove 후 Add 합니다.
    /// </summary>
    public static void BindButtonClick(Button button)
    {
        if (button == null) return;
        if (IsTransientDropdownButton(button)) return;

        if (button.GetComponent<ButtonClickSfxBound>() == null)
            button.gameObject.AddComponent<ButtonClickSfxBound>();

        button.onClick.RemoveListener(PlayButtonClickStatic);
        button.onClick.AddListener(PlayButtonClickStatic);
    }

    /// <summary>
    /// TMP_Dropdown이 열릴 때 만드는 임시 Blocker/리스트 버튼은 매 스캔마다
    /// 건드리면 Show 중 메인 스레드가 크게 흔들릴 수 있어 제외합니다.
    /// </summary>
    private static bool IsTransientDropdownButton(Button button)
    {
        Transform t = button.transform;
        while (t != null)
        {
            string n = t.name;
            if (n == "Blocker" || n == "Dropdown List")
                return true;
            t = t.parent;
        }
        return false;
    }

    /// <summary>
    /// 로드된 모든 씬의 Button·드롭다운에 클릭음을 연결합니다.
    /// </summary>
    public static void BindAllClickSfx()
    {
        BindAllButtons();
        BindAllDropdowns();
    }

    /// <summary>
    /// 로드된 모든 씬의 Button에 클릭음을 연결합니다.
    /// </summary>
    public static void BindAllButtons()
    {
        Button[] buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
            BindButtonClick(buttons[i]);
    }

    /// <summary>
    /// 로드된 모든 씬의 TMP/UGUI 드롭다운에 열기·선택 클릭음을 연결합니다.
    /// 리스트 임시 버튼은 스캔하지 않습니다.
    /// </summary>
    public static void BindAllDropdowns()
    {
        TMP_Dropdown[] tmpDropdowns = Object.FindObjectsByType<TMP_Dropdown>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < tmpDropdowns.Length; i++)
            BindDropdownClick(tmpDropdowns[i]);

        Dropdown[] uguiDropdowns = Object.FindObjectsByType<Dropdown>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < uguiDropdowns.Length; i++)
            BindDropdownClick(uguiDropdowns[i]);
    }

    /// <summary>
    /// 단일 TMP 드롭다운에 클릭음을 연결합니다.
    /// </summary>
    public static void BindDropdownClick(TMP_Dropdown dropdown)
    {
        if (dropdown == null) return;
        EnsureDropdownClickSfx(dropdown.gameObject);
    }

    /// <summary>
    /// 단일 UGUI 드롭다운에 클릭음을 연결합니다.
    /// </summary>
    public static void BindDropdownClick(Dropdown dropdown)
    {
        if (dropdown == null) return;
        EnsureDropdownClickSfx(dropdown.gameObject);
    }

    private static void EnsureDropdownClickSfx(GameObject target)
    {
        if (target.GetComponent<DropdownClickSfxBound>() == null)
            target.AddComponent<DropdownClickSfxBound>();
    }

    private static void PlayButtonClickStatic()
    {
        if (Instance == null) return;
        Instance.PlayButtonClick();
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

    /// <summary>메인메뉴 인트로에서 "외식업" 도장이 쿵 찍힐 때 재생합니다. volumeScale은 원래 소리의 몇 배인지입니다.</summary>
    public void PlayIntroStamp(float volumeScale = 1f)
    {
        if (introStampClip == null || source == null) return;
        source.PlayOneShot(introStampClip, volumeScale);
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
        if (clip == null || source == null) return;
        source.PlayOneShot(clip);
    }

    /// <summary>
    /// 클릭음이 연결된 버튼 마커.
    /// </summary>
    [DisallowMultipleComponent]
    private sealed class ButtonClickSfxBound : MonoBehaviour
    {
    }

    /// <summary>
    /// 드롭다운 캡션 클릭(열기/다시 눌러 닫기)과 항목 선택 클릭음을 연결합니다.
    /// 항목 선택은 목록이 열린 상태의 onValueChanged만 재생해 코드로 값을 넣을 때는 무음입니다.
    /// </summary>
    [DisallowMultipleComponent]
    private sealed class DropdownClickSfxBound : MonoBehaviour, IPointerClickHandler
    {
        private TMP_Dropdown tmpDropdown;
        private Dropdown uguiDropdown;

        private void OnEnable()
        {
            tmpDropdown = GetComponent<TMP_Dropdown>();
            uguiDropdown = tmpDropdown == null ? GetComponent<Dropdown>() : null;

            if (tmpDropdown != null)
            {
                tmpDropdown.onValueChanged.RemoveListener(OnValueChanged);
                tmpDropdown.onValueChanged.AddListener(OnValueChanged);
            }

            if (uguiDropdown != null)
            {
                uguiDropdown.onValueChanged.RemoveListener(OnValueChanged);
                uguiDropdown.onValueChanged.AddListener(OnValueChanged);
            }
        }

        private void OnDisable()
        {
            if (tmpDropdown != null)
                tmpDropdown.onValueChanged.RemoveListener(OnValueChanged);

            if (uguiDropdown != null)
                uguiDropdown.onValueChanged.RemoveListener(OnValueChanged);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (tmpDropdown != null)
            {
                if (tmpDropdown.IsInteractable())
                    PlayButtonClickStatic();
                return;
            }

            if (uguiDropdown != null && uguiDropdown.IsInteractable())
                PlayButtonClickStatic();
        }

        private void OnValueChanged(int _)
        {
            if (tmpDropdown != null)
            {
                if (tmpDropdown.IsInteractable() && tmpDropdown.IsExpanded)
                    PlayButtonClickStatic();
                return;
            }

            if (uguiDropdown != null && uguiDropdown.IsInteractable() && IsUguiExpanded(uguiDropdown))
                PlayButtonClickStatic();
        }

        private static bool IsUguiExpanded(Dropdown dropdown)
        {
            Transform list = dropdown.transform.Find("Dropdown List");
            return list != null && list.gameObject.activeInHierarchy;
        }
    }
}
