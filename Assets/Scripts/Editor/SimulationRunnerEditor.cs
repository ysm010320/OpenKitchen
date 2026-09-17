#if UNITY_EDITOR
using Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
[CustomEditor(typeof(SimulationRunner))]
public class SimulationRunnerEditor : Editor
{
    private const string SavedPlacementKey =
        "SimulationRunnerEditor.SavedGuestPlacement.V2";

    static SimulationRunnerEditor()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorSceneManager.sceneOpened -= OnSceneOpened;
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    public override void OnInspectorGUI()
    {
        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();

        SimulationRunner runner = (SimulationRunner)target;
        GuestPlacementSettings placement = runner.guestPlacement;

        if (EditorGUI.EndChangeCheck())
        {
            SavePlacementAutomatically(runner);
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("손님 배치 값 저장", EditorStyles.boldLabel);

        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "Play 중 바꾼 값은 아래 버튼을 눌러야 Play 종료 후에도 유지됩니다.",
                MessageType.Warning
            );

            if (GUILayout.Button("현재 손님 배치 값을 씬에 저장"))
            {
                SavePlacementAfterPlay(runner);
            }
        }
        else if (GUILayout.Button("현재 손님 배치 값으로 씬 저장"))
        {
            EditorUtility.SetDirty(runner);
            EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
            EditorSceneManager.SaveScene(runner.gameObject.scene);
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("바닥 높이 빠른 테스트", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("입구(스폰) 위치 바닥 높이 샘플"))
            {
                SampleFloorAt(runner, GetSpawnPosition(runner), true);
            }

            if (GUILayout.Button("Table_0 위치 바닥 높이 샘플"))
            {
                SampleFloorAt(runner, GetTablePosition(), false);
            }
        }

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "Play 모드에서 버튼을 누르면 자동 탐색된 바닥 높이를 인스펙터 값에 넣어 줍니다.",
                MessageType.Info
            );
        }
    }

    private static void SavePlacementAfterPlay(SimulationRunner runner)
    {
        if (runner == null || runner.guestPlacement == null) return;

        EditorPrefs.SetString(
            SavedPlacementKey,
            JsonUtility.ToJson(runner.guestPlacement)
        );
        Debug.Log("[SimulationRunner] 현재 손님 배치 값을 저장했습니다. Play 종료 후 씬에 반영됩니다.");
    }

    private static void SavePlacementAutomatically(SimulationRunner runner)
    {
        if (runner == null || runner.guestPlacement == null) return;

        EditorPrefs.SetString(
            SavedPlacementKey,
            JsonUtility.ToJson(runner.guestPlacement)
        );

        EditorUtility.SetDirty(runner);
        if (!Application.isPlaying && runner.gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            SimulationRunner editRunner =
                Object.FindFirstObjectByType<SimulationRunner>(
                    FindObjectsInactive.Include
                );

            if (editRunner != null)
            {
                SavePlacementAutomatically(editRunner);
            }
            return;
        }

        if (state != PlayModeStateChange.EnteredEditMode ||
            !EditorPrefs.HasKey(SavedPlacementKey))
        {
            return;
        }

        SimulationRunner runner = Object.FindFirstObjectByType<SimulationRunner>(
            FindObjectsInactive.Include
        );
        if (runner == null) return;

        RestoreSavedPlacement(runner);
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        // 편집 중에는 씬에 저장된 Inspector 값을 원본으로 사용합니다.
        // 실행 중 시뮬레이션 씬으로 전환될 때만 마지막 저장값을 적용합니다.
        if (!Application.isPlaying ||
            !EditorPrefs.HasKey(SavedPlacementKey)) return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            SimulationRunner runner = root.GetComponentInChildren<SimulationRunner>(true);
            if (runner != null)
            {
                RestoreSavedPlacement(runner);
                return;
            }
        }
    }

    private static void RestoreSavedPlacement(SimulationRunner runner)
    {
        if (runner == null || !EditorPrefs.HasKey(SavedPlacementKey)) return;

        string json = EditorPrefs.GetString(SavedPlacementKey, string.Empty);
        if (string.IsNullOrEmpty(json)) return;

        Undo.RecordObject(runner, "Save Guest Placement Settings");
        if (runner.guestPlacement == null)
        {
            runner.guestPlacement = new GuestPlacementSettings();
        }

        JsonUtility.FromJsonOverwrite(json, runner.guestPlacement);
        EditorUtility.SetDirty(runner);
        Scene scene = runner.gameObject.scene;
        if (!Application.isPlaying && scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SimulationRunner] 저장한 손님 배치 값을 씬에 반영했습니다.");
        }
    }

    private static void SampleFloorAt(
        SimulationRunner runner,
        Vector3 position,
        bool isSpawn
    )
    {
        GuestPlacementSettings placement = runner.guestPlacement;
        float detected = RestaurantFloorUtility.GetFloorHeightAt(
            position,
            placement.floorSamplePadding
        );

        Undo.RecordObject(runner, "Sample Floor Height");

        if (isSpawn)
        {
            placement.spawnAreaFloorHeight = detected;
        }
        else
        {
            placement.diningAreaFloorHeight = detected;
        }

        EditorUtility.SetDirty(runner);
        Debug.Log(
            $"[SimulationRunner] {(isSpawn ? "입구" : "식당")} 바닥 Y = {detected:F3} (position {position})"
        );
    }

    private static Vector3 GetSpawnPosition(SimulationRunner runner)
    {
        if (runner.guestSpawnPoint != null)
        {
            return runner.guestSpawnPoint.position;
        }

        GameObject spawn = GameObject.Find("GuestSpawnPoint");
        return spawn != null ? spawn.transform.position : Vector3.zero;
    }

    private static Vector3 GetTablePosition()
    {
        GameObject table = GameObject.Find("Table_0");
        return table != null ? table.transform.position : Vector3.zero;
    }
}
#endif
