#if UNITY_EDITOR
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
