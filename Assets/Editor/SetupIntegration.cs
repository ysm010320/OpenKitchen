using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using NodeSystem;
using Simulation;
using UnityEngine.UI;

public class SetupIntegration : EditorWindow
{
    [MenuItem("Tools/Setup MVP Integration")]
    public static void ShowWindow()
    {
        GetWindow<SetupIntegration>("Integration Setup");
    }

    private void OnGUI()
    {
        GUILayout.Label("Block to VR MVP Setup", EditorStyles.boldLabel);

        if (GUILayout.Button("1. Setup VRSimulationScene"))
        {
            SetupVRScene();
        }

        if (GUILayout.Button("2. Add Run Button to UI Scene"))
        {
            SetupUIRunButton();
        }

        if (GUILayout.Button("3. Add Scenes to Build Settings"))
        {
            AddScenesToBuild();
        }

        if (GUILayout.Button("4. Populate VR Scene with Prefabs"))
        {
            PopulateVRSceneWithPrefabs();
        }
    }

    private void SetupVRScene()
    {
        // 새로운 씬 생성
        Scene vrScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        
        // SimulationRunner 추가
        GameObject runnerObj = new GameObject("SimulationRunner");
        runnerObj.AddComponent<SimulationRunner>();

        // 바닥 및 목적지(Table) 추가 (시뮬레이션 인식을 위해)
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        
        GameObject table = GameObject.CreatePrimitive(PrimitiveType.Cube);
        table.name = "Table_1";
        table.transform.position = new Vector3(2f, 0.5f, 5f);
        table.GetComponent<Renderer>().sharedMaterial.color = Color.red;

        // 씬 저장
        string scenePath = "Assets/Scenes/VRSimulationScene.unity";
        System.IO.Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(vrScene, scenePath);
        Debug.Log("VRSimulationScene이 생성되었습니다.");
    }

    private void PopulateVRSceneWithPrefabs()
    {
        string scenePath = "Assets/Scenes/VRSimulationScene.unity";
        if (!System.IO.File.Exists(scenePath))
        {
            Debug.LogError($"Scene not found: {scenePath}");
            return;
        }

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // Ensure SimulationRunner exists
        SimulationRunner runner = Object.FindObjectOfType<SimulationRunner>();
        if (runner == null)
        {
            GameObject runnerObj = new GameObject("SimulationRunner");
            runner = runnerObj.AddComponent<SimulationRunner>();
            Debug.Log("Created SimulationRunner in scene.");
        }

        // Load prefabs with sensible fallbacks
        GameObject tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Simulation/Table.prefab");
        if (tablePrefab == null) tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Simulation/TablePrefab.prefab");
        if (tablePrefab == null) tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Dinner table/Prefabs/Table.prefab");

        GameObject kitchenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Simulation/KitchenCounterPrefab.prefab");

        GameObject malePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Simulation/casual_Male_G.prefab");
        GameObject femalePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Simulation/casual_Female_G.prefab");

        if (tablePrefab == null) Debug.LogError("Table prefab not found (tried common locations).");
        if (kitchenPrefab == null) Debug.LogError("KitchenCounterPrefab not found at Assets/Prefabs/Simulation/KitchenCounterPrefab.prefab");

        // Assign runner prefab refs so inspector shows them
        if (runner != null)
        {
            if (runner.tablePrefab == null && tablePrefab != null) runner.tablePrefab = tablePrefab;
            if (runner.kitchenCounterPrefab == null && kitchenPrefab != null) runner.kitchenCounterPrefab = kitchenPrefab;
            if (runner.maleGuestPrefab == null && malePrefab != null) runner.maleGuestPrefab = malePrefab;
            if (runner.femaleGuestPrefab == null && femalePrefab != null) runner.femaleGuestPrefab = femalePrefab;
            EditorUtility.SetDirty(runner);
        }

        // Parent container
        GameObject parent = GameObject.Find("Environment");
        if (parent == null) parent = new GameObject("Environment");

        // Create 2x2 grid of tables (Table_0 .. Table_3)
        for (int tableId = 0; tableId < 4; tableId++)
        {
            string tableName = $"Table_{tableId}";
            if (GameObject.Find(tableName) != null) continue; // don't duplicate

            int row = tableId / 2;
            int col = tableId % 2;
            Vector3 pos = new Vector3(col * 3f, 0.5f, 1f + row * 3f);

            GameObject tableGO = null;
            if (tablePrefab != null)
            {
                tableGO = (GameObject)PrefabUtility.InstantiatePrefab(tablePrefab);
                tableGO.name = tableName;
                tableGO.transform.position = pos;
                tableGO.transform.SetParent(parent.transform);
            }
            else
            {
                tableGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tableGO.name = tableName;
                tableGO.transform.position = pos;
                tableGO.transform.localScale = new Vector3(1.5f, 0.5f, 1.5f);
                tableGO.transform.SetParent(parent.transform);
            }
        }

        // Create kitchen
        if (GameObject.Find("KitchenCounter") == null)
        {
            Vector3 kitchenPos = new Vector3(6f, 0.5f, -3f);
            if (kitchenPrefab != null)
            {
                var k = (GameObject)PrefabUtility.InstantiatePrefab(kitchenPrefab);
                k.name = "KitchenCounter";
                k.transform.position = kitchenPos;
                k.transform.SetParent(parent.transform);
            }
            else
            {
                GameObject k = GameObject.CreatePrimitive(PrimitiveType.Cube);
                k.name = "KitchenCounter";
                k.transform.position = kitchenPos;
                k.transform.localScale = new Vector3(3f, 1f, 2f);
                k.transform.SetParent(parent.transform);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("VRSimulationScene populated with tables and kitchen (guests excluded). Save complete.");
    }
    private void SetupUIRunButton()
    {
        // 현재 활성화된 씬(에디터)에서 Canvas 찾기
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("현재 씬에 Canvas가 없습니다.");
            return;
        }

        // Run 버튼용 게임오브젝트 생성
        GameObject btnObj = new GameObject("RunSimulationButton");
        btnObj.transform.SetParent(canvas.transform, false);
        
        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1, 1);
        rect.anchorMax = new Vector2(1, 1);
        rect.pivot = new Vector2(1, 1);
        rect.anchoredPosition = new Vector2(-20, -20);
        rect.sizeDelta = new Vector2(160, 60);

        Image img = btnObj.AddComponent<Image>();
        img.color = Color.yellow;

        Button btn = btnObj.AddComponent<Button>();
        RunButton runBtn = btnObj.AddComponent<RunButton>();
        runBtn.targetSceneName = "VRSimulationScene";

        btn.onClick.AddListener(runBtn.ExecuteSimulation);

        // 텍스트 추가
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(btnObj.transform, false);
        Text txt = textObj.AddComponent<Text>();
        txt.text = "RUN VR SIMULATION";
        txt.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        txt.color = Color.black;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.resizeTextForBestFit = true;
        
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;

        Debug.Log("Run 버튼 생성 완료");
    }

    private void AddScenesToBuild()
    {
        EditorBuildSettingsScene[] original = EditorBuildSettings.scenes;
        var newScenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();

        bool hasSample = false;
        bool hasVR = false;

        foreach (var s in original)
        {
            newScenes.Add(s);
            if (s.path.Contains("SampleScene")) hasSample = true;
            if (s.path.Contains("VRSimulationScene")) hasVR = true;
        }

        if (!hasSample) newScenes.Add(new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true));
        if (!hasVR) newScenes.Add(new EditorBuildSettingsScene("Assets/Scenes/VRSimulationScene.unity", true));

        EditorBuildSettings.scenes = newScenes.ToArray();
        Debug.Log("Build Settings 씬 등록 완료");
    }
}
