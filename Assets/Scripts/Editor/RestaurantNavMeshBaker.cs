#if UNITY_EDITOR
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Simulation.EditorTools
{
    [InitializeOnLoad]
    public static class RestaurantNavMeshBaker
    {
        private const string ScenePath = "Assets/Scenes/VRSimulationScene.unity";
        private const string DataPath = "Assets/Scenes/VRSimulationNavMesh.asset";
        private const string PendingKey = "BlockSimu.RestaurantNavMeshBakePending";

        static RestaurantNavMeshBaker()
        {
            if (!EditorPrefs.GetBool(PendingKey, true)) return;
            EditorApplication.delayCall += BakeWhenReady;
        }

        [MenuItem("Tools/Block-Simu/VR 식당 NavMesh 다시 베이크")]
        public static void BakeFromMenu()
        {
            BakeScene(true);
        }

        private static void BakeWhenReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += BakeWhenReady;
                return;
            }

            BakeScene(false);
        }

        private static void BakeScene(bool forceOpen)
        {
            Scene originalScene = SceneManager.GetActiveScene();
            bool openedTemporarily = originalScene.path != ScenePath;
            if (openedTemporarily && !forceOpen && originalScene.isDirty)
            {
                Debug.LogWarning("[NavMesh Bake] 저장하지 않은 씬이 있어 자동 베이크를 보류했습니다. Tools 메뉴에서 실행하세요.");
                return;
            }

            Scene scene = openedTemporarily
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : originalScene;

            GameObject root = GameObject.Find("Restaurant NavMesh");
            if (root == null)
            {
                root = new GameObject("Restaurant NavMesh");
            }

            NavMeshSurface surface = root.GetComponent<NavMeshSurface>();
            if (surface == null)
            {
                surface = root.AddComponent<NavMeshSurface>();
            }

            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            surface.layerMask = ~0;
            surface.BuildNavMesh();

            if (surface.navMeshData == null)
            {
                Debug.LogError("[NavMesh Bake] NavMeshData 생성에 실패했습니다.");
                return;
            }

            string currentDataPath = AssetDatabase.GetAssetPath(surface.navMeshData);
            if (string.IsNullOrEmpty(currentDataPath))
            {
                NavMeshData existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(DataPath);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(surface.navMeshData, DataPath);
                }
                else
                {
                    // 새로 구운 데이터를 기존 에셋에 덮어써서 씬이 에셋을 가리키게 한다.
                    // (에셋이 아닌 NavMeshData가 씬에 들어가면 씬 파일이 바이너리로 저장된다.)
                    EditorUtility.CopySerialized(surface.navMeshData, existing);
                    EditorUtility.SetDirty(existing);
                    surface.navMeshData = existing;
                }
            }

            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            EditorPrefs.SetBool(PendingKey, false);
            Debug.Log($"[NavMesh Bake] 완료: {ScenePath}, data={AssetDatabase.GetAssetPath(surface.navMeshData)}");
        }
    }
}
#endif
