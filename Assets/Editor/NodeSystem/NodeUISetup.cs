using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using NodeSystem;

public class NodeUISetup
{
    [MenuItem("Node System/Setup Canvas and Prefabs")]
    public static void SetupNodeUI()
    {
        // 1. Setup Canvas
        GameObject canvasObj = new GameObject("NodeCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasObj.AddComponent<CanvasScaler>();
        canvasObj.AddComponent<GraphicRaycaster>();

        // 2. Setup WorkspacePanel
        GameObject workspaceObj = new GameObject("WorkspacePanel");
        workspaceObj.transform.SetParent(canvasObj.transform, false);
        RectTransform workspaceRect = workspaceObj.AddComponent<RectTransform>();
        workspaceRect.anchorMin = Vector2.zero;
        workspaceRect.anchorMax = Vector2.one;
        workspaceRect.sizeDelta = Vector2.zero; // Stretch
        Image workspaceImage = workspaceObj.AddComponent<Image>();
        workspaceImage.color = new Color(0.15f, 0.15f, 0.15f, 1f); // Dark gray background

        NodeWorkspaceManager manager = workspaceObj.AddComponent<NodeWorkspaceManager>();

        // 3. Setup Layers
        GameObject lineLayerObj = new GameObject("LineLayer");
        lineLayerObj.transform.SetParent(workspaceObj.transform, false);
        RectTransform lineLayerRect = lineLayerObj.AddComponent<RectTransform>();
        lineLayerRect.anchorMin = Vector2.zero;
        lineLayerRect.anchorMax = Vector2.one;
        lineLayerRect.sizeDelta = Vector2.zero; // Stretch

        GameObject nodeLayerObj = new GameObject("NodeLayer");
        nodeLayerObj.transform.SetParent(workspaceObj.transform, false);
        RectTransform nodeLayerRect = nodeLayerObj.AddComponent<RectTransform>();
        nodeLayerRect.anchorMin = Vector2.zero;
        nodeLayerRect.anchorMax = Vector2.one;
        nodeLayerRect.sizeDelta = Vector2.zero; // Stretch

        manager.lineLayer = lineLayerRect;
        manager.nodeLayer = nodeLayerRect;

        // Setup Spawn Buttons dynamically
        string[] blockTypes = { "SpawnGuest", "MoveToTable", "ChooseFood", "OrderFood", "MakeFood", "WaitFood" };
        Color[] btnColors = { Color.green, Color.cyan, Color.magenta, Color.yellow, new Color(1f, 0.5f, 0f), new Color(0.8f, 0.2f, 0.2f) };

        for (int i = 0; i < blockTypes.Length; i++)
        {
            GameObject btnObj = new GameObject(blockTypes[i] + "_Button");
            btnObj.transform.SetParent(canvasObj.transform, false);
            RectTransform btnRect = btnObj.AddComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0, 1); btnRect.anchorMax = new Vector2(0, 1); btnRect.pivot = new Vector2(0, 1);
            btnRect.anchoredPosition = new Vector2(20 + (i * 130), -20);
            btnRect.sizeDelta = new Vector2(120, 40);
            
            Image btnImage = btnObj.AddComponent<Image>();
            btnImage.color = btnColors[i];
            Button spawnBtn = btnObj.AddComponent<Button>();

            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(btnObj.transform, false);
            Text txt = textObj.AddComponent<Text>();
            txt.text = blockTypes[i];
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.color = Color.black; txt.alignment = TextAnchor.MiddleCenter;
            RectTransform txtRect = textObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero; txtRect.anchorMax = Vector2.one; txtRect.sizeDelta = Vector2.zero;

            TestSpawner spawner = btnObj.AddComponent<TestSpawner>();
            spawner.manager = manager;
            spawner.targetBlockType = blockTypes[i];
            UnityEditor.Events.UnityEventTools.AddPersistentListener(spawnBtn.onClick, spawner.SpawnRandomNode);
        }

        // We can't easily hook a persistent unity event to a dynamic un-serialized object 
        // that takes vector2 random range in Editor script without a custom helper, 
        // so we will attach a simple Spawner script below.

        // 4. Create UI Prefabs
        EnsureDirectory("Assets/Prefabs/NodeSystem");

        // Block Prefab
        GameObject blockObj = new GameObject("BlockNodePrefab");
        RectTransform blockRect = blockObj.AddComponent<RectTransform>();
        blockRect.sizeDelta = new Vector2(220, 120);
        Image blockImage = blockObj.AddComponent<Image>();
        blockImage.color = new Color(0.25f, 0.25f, 0.25f, 1f);
        BlockNode blockNode = blockObj.AddComponent<BlockNode>();

        // Header
        GameObject headerObj = new GameObject("Header");
        headerObj.transform.SetParent(blockObj.transform, false);
        RectTransform headerRect = headerObj.AddComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0, 1);
        headerRect.anchorMax = new Vector2(1, 1);
        headerRect.pivot = new Vector2(0.5f, 1);
        headerRect.sizeDelta = new Vector2(0, 30);
        Image headerImage = headerObj.AddComponent<Image>();
        headerImage.color = new Color(0.4f, 0.4f, 0.45f, 1f);

        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(headerObj.transform, false);
        Text titleText = titleObj.AddComponent<Text>();
        titleText.text = "Unknown";
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.color = Color.white;
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = Vector2.zero; titleRect.anchorMax = Vector2.one; titleRect.sizeDelta = Vector2.zero;

        // Input Pin
        GameObject inputPinObj = new GameObject("InputPin");
        inputPinObj.transform.SetParent(blockObj.transform, false);
        RectTransform inputRect = inputPinObj.AddComponent<RectTransform>();
        inputRect.anchorMin = new Vector2(0, 0.5f);
        inputRect.anchorMax = new Vector2(0, 0.5f);
        inputRect.pivot = new Vector2(0.5f, 0.5f);
        inputRect.anchoredPosition = new Vector2(10, 0); 
        inputRect.sizeDelta = new Vector2(20, 20);
        Image inputImage = inputPinObj.AddComponent<Image>();
        inputImage.color = Color.red;
        NodePin inputNodePin = inputPinObj.AddComponent<NodePin>();
        inputNodePin.pinType = NodePin.PinType.Input;
        inputNodePin.parentNode = blockNode;
        blockNode.inputPins.Add(inputNodePin); // Assign reference

        // Output Pin
        GameObject outputPinObj = new GameObject("OutputPin");
        outputPinObj.transform.SetParent(blockObj.transform, false);
        RectTransform outputRect = outputPinObj.AddComponent<RectTransform>();
        outputRect.anchorMin = new Vector2(1, 0.5f);
        outputRect.anchorMax = new Vector2(1, 0.5f);
        outputRect.pivot = new Vector2(0.5f, 0.5f);
        outputRect.anchoredPosition = new Vector2(-10, 0);
        outputRect.sizeDelta = new Vector2(20, 20);
        Image outputImage = outputPinObj.AddComponent<Image>();
        outputImage.color = Color.cyan;
        NodePin outputNodePin = outputPinObj.AddComponent<NodePin>();
        outputNodePin.pinType = NodePin.PinType.Output;
        outputNodePin.parentNode = blockNode;
        blockNode.outputPins.Add(outputNodePin); // Assign reference

        // Save Block Prefab
        string blockPath = "Assets/Prefabs/NodeSystem/BlockNode.prefab";
        GameObject savedBlock = PrefabUtility.SaveAsPrefabAsset(blockObj, blockPath);
        Object.DestroyImmediate(blockObj);

        // Connection Line Prefab
        GameObject lineObj = new GameObject("ConnectionLinePrefab");
        RectTransform lineObjRect = lineObj.AddComponent<RectTransform>();
        lineObjRect.pivot = new Vector2(0.5f, 0.5f);
        lineObjRect.sizeDelta = new Vector2(100, 6); // thickness 6
        Image lineGraphic = lineObj.AddComponent<Image>();
        lineGraphic.color = Color.white;
        ConnectionLine connectionLine = lineObj.AddComponent<ConnectionLine>();

        string linePath = "Assets/Prefabs/NodeSystem/ConnectionLine.prefab";
        GameObject savedLine = PrefabUtility.SaveAsPrefabAsset(lineObj, linePath);
        Object.DestroyImmediate(lineObj);

        // Ref to manager
        manager.blockPrefab = savedBlock;
        manager.connectionLinePrefab = savedLine;

        Debug.Log("UI Setup Completed! Press Play and click the spawn buttons to spawn nodes.");
    }

    private static void EnsureDirectory(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
