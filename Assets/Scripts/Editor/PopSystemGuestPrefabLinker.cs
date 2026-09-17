#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pop System Pro의 People Prefabs를 남녀로 나눠 VR 시뮬레이션 씬에 자동 연결했음.
/// </summary>
[InitializeOnLoad]
public static class PopSystemGuestPrefabLinker
{
    private const string PeopleFolder = "Assets/Pop System Pro/Prefabs/People Prefabs";
    private const string SimulationScene = "Assets/Scenes/VRSimulationScene.unity";
    private const string SessionKey = "PopSystemPro.GuestPrefabs.Linked.v1";

    static PopSystemGuestPrefabLinker()
    {
        EditorApplication.delayCall += LinkOnce;
    }

    private static void LinkOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            SessionState.GetBool(SessionKey, false))
        {
            return;
        }

        LinkPeoplePrefabs();
        SessionState.SetBool(SessionKey, true);
    }

    [MenuItem("Tools/Pop System Pro/시뮬레이션 손님 프리팹 전체 연결")]
    public static void LinkPeoplePrefabs()
    {
        List<GameObject> males = LoadPrefabs("Man_");
        List<GameObject> females = LoadPrefabs("Girl_");

        Scene scene = SceneManager.GetSceneByPath(SimulationScene);
        bool openedTemporarily = !scene.IsValid() || !scene.isLoaded;
        if (openedTemporarily)
        {
            scene = EditorSceneManager.OpenScene(SimulationScene, OpenSceneMode.Additive);
        }

        Simulation.SimulationRunner runner = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            runner = root.GetComponentInChildren<Simulation.SimulationRunner>(true);
            if (runner != null) break;
        }

        if (runner == null)
        {
            Debug.LogError("[Pop System Pro] VRSimulationScene에서 SimulationRunner를 찾지 못했음.");
        }
        else
        {
            SerializedObject serializedRunner = new SerializedObject(runner);
            SetArray(serializedRunner.FindProperty("maleGuestPrefabs"), males);
            SetArray(serializedRunner.FindProperty("femaleGuestPrefabs"), females);
            serializedRunner.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(runner);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Pop System Pro] 손님 연결 완료: 남자 {males.Count}명, 여자 {females.Count}명");
        }

        if (openedTemporarily && scene.IsValid())
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static List<GameObject> LoadPrefabs(string prefix)
    {
        List<GameObject> result = new List<GameObject>();
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PeopleFolder });
        Array.Sort(guids, (a, b) => string.CompareOrdinal(
            AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null) result.Add(prefab);
        }

        return result;
    }

    private static void SetArray(SerializedProperty property, List<GameObject> prefabs)
    {
        property.arraySize = prefabs.Count;
        for (int i = 0; i < prefabs.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
        }
    }
}
#endif
