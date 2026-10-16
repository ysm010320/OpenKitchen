using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 메인메뉴·블록에디터 배경음악을 씬 전환 동안 유지하는 싱글톤.
///
/// 주요 기능
/// - DontDestroyOnLoad로 MainMenu / BlockEditor / BlockEditorWizard 전환 시 끊김 없이 유지
/// - 시뮬레이션·결과 등 그 외 씬에서는 정지 후 제거
/// - 씬마다 둔 스포너가 이미 인스턴스가 있으면 자기 자신을 파괴해 중복 재생을 막음
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class MenuBackgroundMusic : MonoBehaviour
{
    private static MenuBackgroundMusic instance;

    [SerializeField] private AudioSource source;

    private static bool IsMenuOrEditorScene(string sceneName)
    {
        return sceneName == "MainMenu"
            || sceneName == "BlockEditor"
            || sceneName == "BlockEditorWizard";
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        if (source == null)
            source = GetComponent<AudioSource>();

        ConfigureSource();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        if (IsMenuOrEditorScene(SceneManager.GetActiveScene().name))
            PlayIfNeeded();
        else
            StopAndDestroy();
    }

    private void OnDestroy()
    {
        if (instance != this)
            return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        instance = null;
    }

    private void ConfigureSource()
    {
        if (source == null)
            return;

        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 0.5f;
    }

    private void PlayIfNeeded()
    {
        if (source == null)
            return;

        // Unity 6 stores the assigned clip on AudioSource.resource;
        // clip can be null in serialized scenes even when m_Resource is set.
        if (source.clip == null && source.resource == null)
            return;

        if (!source.isPlaying)
            source.Play();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IsMenuOrEditorScene(scene.name))
        {
            PlayIfNeeded();
            return;
        }

        StopAndDestroy();
    }

    private void StopAndDestroy()
    {
        if (source != null)
            source.Stop();

        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }

        Destroy(gameObject);
    }
}
