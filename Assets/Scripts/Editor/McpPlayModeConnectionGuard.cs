// MCP 패키지 어셈블리는 아래 심볼이 모두 정의돼 있을 때만 컴파일되므로 같은 조건으로 감쌉니다.
// (패키지 업데이트 직후 의존성 복원 전에는 심볼이 없어 이 스크립트가 컴파일 에러를 내는 것을 방지)
#if UNITY_EDITOR && UNITY_MCP_READY && UNITY_MCP_DEPS_6
using UnityEditor;
using com.IvanMurzak.Unity.MCP;

/// <summary>
/// Play 모드 진입 시 MCP 플러그인을 완전히 내려 Play 중 인증/핸드셰이크 오류 로그를 방지합니다.
/// Edit 모드 복귀 후 KeepConnected 설정에 따라 다시 연결합니다.
/// </summary>
[InitializeOnLoad]
internal static class McpPlayModeConnectionGuard
{
    private const string SuppressKey = "BlockEditor.McpPlayModeConnectionGuard.Suppress";
    private const string RestoreKeepConnectedKey = "BlockEditor.McpPlayModeConnectionGuard.RestoreKeepConnected";

    static McpPlayModeConnectionGuard()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        AssemblyReloadEvents.afterAssemblyReload += OnAfterAssemblyReload;
        ApplySuppressionIfNeeded();
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            SessionState.SetBool(SuppressKey, true);
            SessionState.SetBool(RestoreKeepConnectedKey, UnityMcpPluginEditor.KeepConnected);
            UnityMcpPluginEditor.KeepConnected = false;
            TearDownMcpIfPossible();
            return;
        }

        if (state != PlayModeStateChange.EnteredEditMode)
            return;

        SessionState.EraseBool(SuppressKey);
        UnityMcpPluginEditor.KeepConnected =
            SessionState.GetBool(RestoreKeepConnectedKey, UnityMcpPluginEditor.KeepConnected);
        SessionState.EraseBool(RestoreKeepConnectedKey);

        if (!UnityMcpPluginEditor.KeepConnected || !UnityMcpPluginEditor.HasInstance)
            return;

        UnityMcpPluginEditor.Instance.BuildMcpPluginIfNeeded();
        UnityMcpPluginEditor.ConnectIfNeeded();
    }

    private static void OnAfterAssemblyReload()
    {
        ApplySuppressionIfNeeded();
    }

    private static void ApplySuppressionIfNeeded()
    {
        if (!SessionState.GetBool(SuppressKey, false))
            return;

        UnityMcpPluginEditor.KeepConnected = false;
        TearDownMcpIfPossible();
    }

    private static void TearDownMcpIfPossible()
    {
        if (!UnityMcpPluginEditor.HasInstance)
            return;

        UnityMcpPluginEditor editor = UnityMcpPluginEditor.Instance;
        if (editor.HasMcpPluginInstance)
            editor.DisposeMcpPluginInstance();

        editor.DisconnectImmediate();
    }
}
#endif
