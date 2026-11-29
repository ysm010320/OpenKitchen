#if UNITY_EDITOR
using UnityEditor;

/// <summary>
/// 플레이를 끝낼 때 남은 시뮬레이션 실행기(씬을 넘어 살아남는 오브젝트)를 정리합니다.
/// (2026-11-30) 예전 노드식 블록 에디터를 지우면서, 그 블록 UI 를 갱신·시험하던 메뉴와 씬 자동 저장은 뺐습니다.
/// </summary>
[InitializeOnLoad]
public static class BlockEditorEditModeUpdater
{
    static BlockEditorEditModeUpdater()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            // Exiting과 Entered 둘 다 정리: Destroy 지연/도메인 리로드로 남은 DDOL 잔여물을 제거합니다.
            if (state == PlayModeStateChange.ExitingPlayMode ||
                state == PlayModeStateChange.EnteredEditMode)
                BlockEditorProjectStorage.DestroyRunnerIfExists();
        };
    }
}
#endif
