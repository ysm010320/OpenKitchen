#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System;
using System.Collections;
using System.Reflection;
using Object = UnityEngine.Object;

/// <summary>
/// Play 버튼을 누르지 않아도 열린 씬의 블록 UI를 최신 한국어 버전으로 갱신합니다.
/// </summary>
[InitializeOnLoad]
public static class BlockEditorEditModeUpdater
{
    private static bool refreshQueued;

    static BlockEditorEditModeUpdater()
    {
        QueueRefresh();
        EditorSceneManager.sceneOpened += (_, __) =>
            QueueRefresh();
        // 프로젝트 파일이 하나 바뀔 때마다 씬을 저장하면 그 저장이 다시
        // projectChanged를 발생시켜 Domain Reload가 반복됩니다.
        // 열린 씬 갱신과 수동 메뉴만 사용합니다.
        EditorApplication.playModeStateChanged += state =>
        {
            // Exiting과 Entered 둘 다 정리: Destroy 지연/도메인 리로드로 남은 DDOL 잔여물을 제거합니다.
            if (state == PlayModeStateChange.ExitingPlayMode ||
                state == PlayModeStateChange.EnteredEditMode)
                BlockEditorProjectStorage.DestroyRunnerIfExists();

            if (state == PlayModeStateChange.EnteredEditMode)
                QueueRefresh();
        };
    }

    private static void QueueRefresh()
    {
        if (refreshQueued || EditorApplication.isPlayingOrWillChangePlaymode) return;
        refreshQueued = true;
        EditorApplication.delayCall += () =>
        {
            refreshQueued = false;
            RefreshOpenScenes();
        };
    }

    [MenuItem("Block/블록 생성 및 연결 테스트")]
    public static void RunBlockCreationAndConnectionTestOnce()
    {
        const string sessionKey = "BlockEditor.FunctionTest.Completed";
        if (SessionState.GetBool(sessionKey, false)) return;

        MonoBehaviour manager = null;
        foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (behaviour != null &&
                behaviour.GetType().FullName == "NodeSystem.NodeWorkspaceManager")
            {
                manager = behaviour;
                break;
            }
        }

        if (manager == null)
        {
            Debug.LogWarning("[블록 기능 테스트] NodeWorkspaceManager를 찾지 못해 대기합니다.");
            return;
        }

        Type managerType = manager.GetType();
        MethodInfo createNode = managerType.GetMethod(
            "CreateNode", new[] { typeof(Vector2), typeof(string) });
        MethodInfo startConnection = managerType.GetMethod("StartConnection");
        MethodInfo finishConnection = managerType.GetMethod("FinishConnection");

        if (createNode == null || startConnection == null || finishConnection == null)
        {
            Debug.LogError("[블록 기능 테스트] 생성 또는 연결 메서드를 찾지 못했습니다.");
            return;
        }

        Component first = null;
        Component second = null;
        Transform lineLayer = managerType.GetField("lineLayer")?.GetValue(manager) as Transform;
        int initialLineCount = lineLayer != null ? lineLayer.childCount : 0;
        try
        {
            first = createNode.Invoke(manager, new object[]
            {
                new Vector2(-180f, 0f), "SeatGuest"
            }) as Component;
            second = createNode.Invoke(manager, new object[]
            {
                new Vector2(180f, 0f), "CookFood"
            }) as Component;

            if (first == null || second == null)
            {
                throw new InvalidOperationException("블록 생성 결과가 null입니다.");
            }

            IList outputs = first.GetType().GetField("outputPins").GetValue(first) as IList;
            IList inputs = second.GetType().GetField("inputPins").GetValue(second) as IList;
            if (outputs == null || inputs == null || outputs.Count == 0 || inputs.Count == 0)
            {
                throw new InvalidOperationException("입력 또는 출력 핀이 없습니다.");
            }

            object outputPin = outputs[0];
            object inputPin = inputs[0];
            startConnection.Invoke(manager, new[] { outputPin });
            finishConnection.Invoke(manager, new[] { inputPin });

            IList outputConnections = outputPin.GetType()
                .GetField("connections").GetValue(outputPin) as IList;
            IList inputConnections = inputPin.GetType()
                .GetField("connections").GetValue(inputPin) as IList;

            if (outputConnections == null || inputConnections == null ||
                outputConnections.Count == 0 || inputConnections.Count == 0)
            {
                throw new InvalidOperationException("연결선이 핀 목록에 등록되지 않았습니다.");
            }

            Debug.Log("[블록 기능 테스트] 통과: 블록 2개 생성 + 출력핀/입력핀 연결 성공");
            SessionState.SetBool(sessionKey, true);
        }
        catch (Exception exception)
        {
            Debug.LogError("[블록 기능 테스트] 실패: " +
                (exception.InnerException?.Message ?? exception.Message));
        }
        finally
        {
            if (first != null) Object.DestroyImmediate(first.gameObject);
            if (second != null) Object.DestroyImmediate(second.gameObject);
            if (lineLayer != null)
            {
                while (lineLayer.childCount > initialLineCount)
                {
                    Object.DestroyImmediate(
                        lineLayer.GetChild(lineLayer.childCount - 1).gameObject
                    );
                }
            }
        }
    }

    [MenuItem("Block/블록 UI 한국어로 즉시 갱신")]
    public static void RefreshOpenScenes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        bool changed = RemoveLegacyBlockEditorObjects();
        foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None))
        {
            if (behaviour == null || !behaviour.gameObject.scene.IsValid())
            {
                continue;
            }

            string typeName = behaviour.GetType().FullName;
            if (typeName == "NodeSystem.NodeWorkspaceManager")
            {
                Canvas editorCanvas = behaviour.GetComponentInParent<Canvas>(true);
                if (editorCanvas != null && editorCanvas.transform.localScale.sqrMagnitude < 0.01f)
                {
                    editorCanvas.transform.localScale = Vector3.one;
                    EditorUtility.SetDirty(editorCanvas.transform);
                }

                // 플레이하지 않아도 압축 블록 버튼을 씬 오브젝트로 생성해서 그대로 저장했음.
                InvokeMethod(behaviour, "CreateFoodButtons");
                InvokeMethod(behaviour, "CreateInGameRunButton");
                InvokeMethod(behaviour, "CreateTrashZone");
                NodeSystem.NodeWorkspaceManager workspaceManager =
                    behaviour as NodeSystem.NodeWorkspaceManager;
                if (workspaceManager != null)
                {
                    // 저장된 작업 블록은 플레이할 때만 불러오므로 편집 씬에 섞인 노드와 선을 제거했음.
                    if (workspaceManager.nodeLayer != null)
                    {
                        for (int i = workspaceManager.nodeLayer.childCount - 1; i >= 0; i--)
                        {
                            Object.DestroyImmediate(workspaceManager.nodeLayer.GetChild(i).gameObject);
                        }
                    }
                    if (workspaceManager.lineLayer != null)
                    {
                        for (int i = workspaceManager.lineLayer.childCount - 1; i >= 0; i--)
                        {
                            Object.DestroyImmediate(workspaceManager.lineLayer.GetChild(i).gameObject);
                        }
                    }
                }
                EditorUtility.SetDirty(behaviour.gameObject);
                changed = true;
            }
        }

        if (changed)
        {
            EditorSceneManager.MarkAllScenesDirty();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[블록 에디터 정리] 구형 UI 삭제 후 씬 저장 완료");
        }

        SceneView.RepaintAll();
    }

    private static void InvokeMethod(object target, string methodName)
    {
        if (target == null) return;
        MethodInfo method = target.GetType().GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
        );
        if (method != null)
        {
            try
            {
                method.Invoke(target, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[{target.GetType().Name}.{methodName}] 호출 실패: {ex.Message}");
            }
        }
    }

    /// <summary>현재 압축 블록 에디터에서 쓰지 않는 구형 생성 버튼을 씬에서 삭제합니다.</summary>
    private static bool RemoveLegacyBlockEditorObjects()
    {
        string[] legacyNames =
        {
            "ChooseFood_Button", "OrderFood_Button", "SetGender_Button",
            "WaitFood_Button", "WaitNextGuest_Button", "EatFood_Button",
            "PopulationGuest_Button", "PopulationGuestButton",
            "FoodComplaint_Button", "SpawnGuest_Button",
            "MoveToTable_Button", "Sit_Button", "MakeFood_Button"
        };

        bool removed = false;
        foreach (Transform transform in Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None))
        {
            if (transform == null || !transform.gameObject.scene.IsValid())
            {
                continue;
            }

            if (Array.IndexOf(legacyNames, transform.name) >= 0)
            {
                Debug.Log("[블록 에디터 정리] 구형 UI 삭제: " + transform.name);
                Object.DestroyImmediate(transform.gameObject);
                removed = true;
            }
        }

        return removed;
    }
}
#endif
