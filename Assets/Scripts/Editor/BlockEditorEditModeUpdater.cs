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
    static BlockEditorEditModeUpdater()
    {
        EditorApplication.delayCall += RefreshOpenScenes;
        EditorApplication.delayCall += RunBlockCreationAndConnectionTestOnce;
        EditorSceneManager.sceneOpened += (_, __) =>
            EditorApplication.delayCall += RefreshOpenScenes;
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
                // 플레이하지 않아도 압축 블록 버튼을 씬 오브젝트로 생성해서 그대로 저장했음.
                behaviour.SendMessage(
                    "CreateFoodButtons",
                    SendMessageOptions.DontRequireReceiver
                );
                behaviour.SendMessage(
                    "CreateInGameRunButton",
                    SendMessageOptions.DontRequireReceiver
                );
                behaviour.SendMessage(
                    "CreateTrashZone",
                    SendMessageOptions.DontRequireReceiver
                );
                behaviour.SendMessage(
                    "RefreshExistingEditorUI",
                    SendMessageOptions.DontRequireReceiver
                );
                EditorUtility.SetDirty(behaviour.gameObject);
                changed = true;
            }
            else if (typeName == "NodeSystem.BlockNode")
            {
                behaviour.SendMessage(
                    "RefreshEditorVisuals",
                    SendMessageOptions.DontRequireReceiver
                );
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
