using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// BlockEditor / BlockEditorWizard 씬 진입 시 Canvas·위자드 패널을 먼저 준비하고
/// PendingLoad 불러오기를 한 번만 실행합니다.
/// </summary>
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public sealed class BlockEditorSceneBootstrap : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        // RuntimeInitializeOnLoadMethod만으로는 최초 씬 로드 때만 실행되어
        // 돌아가기 -> 불러오기로 씬을 재진입해도 재생성되지 않는다.
        // sceneLoaded에 구독해 씬을 다시 열 때마다 재설치를 시도한다.
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryInstall();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryInstall();
    }

    private static void TryInstall()
    {
        if (!Application.isPlaying)
            return;

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName != "BlockEditor" && sceneName != "BlockEditorWizard")
            return;

        if (FindFirstObjectByType<BlockEditorSceneBootstrap>() != null)
            return;

        new GameObject(nameof(BlockEditorSceneBootstrap))
            .AddComponent<BlockEditorSceneBootstrap>();
    }

    private void Awake()
    {
        if (!Application.isPlaying)
            return;

        BlockEditorProjectStorage.ResetPendingLoadGate();
        PrepareScene();
    }

    private void Start()
    {
        if (!Application.isPlaying)
            return;

        StartCoroutine(EnsurePendingLoadAll());
    }

    private static void PrepareScene()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Transform canvasTransform = canvas.transform;
            if (canvasTransform.localScale.sqrMagnitude < 0.01f)
                canvasTransform.localScale = Vector3.one;
        }

        if (SceneManager.GetActiveScene().name != "BlockEditorWizard")
            return;

        BlockEditorWizardPanel wizardPanel =
            FindFirstObjectByType<BlockEditorWizardPanel>(FindObjectsInactive.Include);
        if (wizardPanel != null)
            wizardPanel.enabled = true;
    }

    private static IEnumerator EnsurePendingLoadAll()
    {
        yield return null;

        if (PlayerPrefs.GetInt(BlockEditorProjectStorage.PendingLoadKey, 0) != 1)
            yield break;

        BlockEditorProjectStorage.TryRunPendingLoad();
        yield return BlockEditorProjectStorage.WaitForPendingLoadCompletion();
    }
}
