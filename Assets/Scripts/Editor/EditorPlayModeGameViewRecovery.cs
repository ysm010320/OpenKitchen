#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Unity AI Assistant 등 다른 에디터 창이 열려 있을 때 Game 뷰 입력/렌더가
/// 깨지는 현상을 완화합니다. (New Input System + GameView GrabPixels 이슈)
/// </summary>
[InitializeOnLoad]
internal static class EditorPlayModeGameViewRecovery
{
    private static Type gameViewType;
    private static Vector2 lastFocusedGameViewSize;
    private static bool lastAssistantOpen;

    static EditorPlayModeGameViewRecovery()
    {
        EditorApplication.update += OnEditorUpdate;
        EditorApplication.playModeStateChanged += _ => ResetTracking();
    }

    private static void ResetTracking()
    {
        lastFocusedGameViewSize = Vector2.zero;
        lastAssistantOpen = false;
    }

    private static void OnEditorUpdate()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        RestoreDisabledPointerDevices();

        bool assistantOpen = IsAssistantWindowOpen();
        EditorWindow gameView = GetFocusedGameView();
        if (gameView == null)
        {
            lastAssistantOpen = assistantOpen;
            return;
        }

        Vector2 currentSize = gameView.position.size;
        bool sizeChanged = currentSize != lastFocusedGameViewSize;
        bool assistantStateChanged = assistantOpen != lastAssistantOpen;

        if (assistantOpen && (sizeChanged || assistantStateChanged))
        {
            RefreshGameViewRender(gameView);
        }

        lastFocusedGameViewSize = currentSize;
        lastAssistantOpen = assistantOpen;
    }

    private static bool IsAssistantWindowOpen()
    {
        return Resources.FindObjectsOfTypeAll<EditorWindow>()
            .Any(window => window != null && window.GetType().Name == "AssistantWindow");
    }

    private static EditorWindow GetFocusedGameView()
    {
        gameViewType ??= typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        if (gameViewType == null)
        {
            return null;
        }

        foreach (EditorWindow window in Resources.FindObjectsOfTypeAll(gameViewType))
        {
            if (window != null && window.hasFocus)
            {
                return window;
            }
        }

        return null;
    }

    private static void RestoreDisabledPointerDevices()
    {
        Mouse mouse = Mouse.current;
        if (mouse != null && !mouse.enabled)
        {
            InputSystem.EnableDevice(mouse);
        }

        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen != null && !touchscreen.enabled)
        {
            InputSystem.EnableDevice(touchscreen);
        }

        Pen pen = Pen.current;
        if (pen != null && !pen.enabled)
        {
            InputSystem.EnableDevice(pen);
        }
    }

    private static void RefreshGameViewRender(EditorWindow gameView)
    {
        // Assistant의 GrabPixels 호출 후 GameView RT/viewport가 어긋나 흐릿해지는 경우가 있어
        // 크기 변경 시 한 번 더 그리도록 요청합니다.
        EditorApplication.QueuePlayerLoopUpdate();
        gameView.Repaint();

        foreach (EditorWindow otherGameView in Resources.FindObjectsOfTypeAll(gameViewType))
        {
            if (otherGameView != null && otherGameView != gameView)
            {
                otherGameView.Repaint();
            }
        }
    }
}
#endif
