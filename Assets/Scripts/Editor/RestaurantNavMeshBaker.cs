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
        private const string FoodPointPendingKey =
            "BlockSimu.TableFoodPointsV1Pending";

        static RestaurantNavMeshBaker()
        {
            if (EditorPrefs.GetBool(PendingKey, true))
                EditorApplication.delayCall += BakeWhenReady;
            if (EditorPrefs.GetBool(FoodPointPendingKey, true))
                EditorApplication.delayCall += CreateFoodPointsWhenReady;
        }

        [MenuItem("Tools/Block-Simu/테이블 FoodPoint 생성")]
        public static void CreateFoodPointsFromMenu()
        {
            CreateAndSaveFoodPoints(true);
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

        private static void CreateFoodPointsWhenReady()
        {
            if (!EditorPrefs.GetBool(FoodPointPendingKey, true)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += CreateFoodPointsWhenReady;
                return;
            }

            CreateAndSaveFoodPoints(false);
        }

        private static void CreateAndSaveFoodPoints(bool forceOpen)
        {
            Scene originalScene = SceneManager.GetActiveScene();
            bool openedTemporarily = originalScene.path != ScenePath;
            if (openedTemporarily && !forceOpen && originalScene.isDirty)
            {
                Debug.LogWarning(
                    "[FoodPoint] 저장하지 않은 씬이 있어 자동 생성을 보류했습니다.");
                return;
            }

            Scene scene = openedTemporarily
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : originalScene;
            int created = 0;

            for (int tableId = 0; tableId < 7; tableId++)
            {
                GameObject table = GameObject.Find($"Table_{tableId}");
                if (table == null) continue;

                Transform root = table.transform.Find("FoodPoints");
                if (root == null)
                {
                    GameObject rootObject = new GameObject("FoodPoints");
                    rootObject.transform.SetParent(table.transform, false);
                    root = rootObject.transform;
                }

                if (root.childCount > 0) continue;

                Renderer[] renderers = table.GetComponentsInChildren<Renderer>(true);
                Bounds bounds = new Bounds(table.transform.position, Vector3.one);
                if (renderers.Length > 0)
                {
                    bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++)
                        bounds.Encapsulate(renderers[i].bounds);
                }

                int pointCount = tableId <= 3 ? 4 : 6;
                for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
                {
                    GameObject pointObject =
                        new GameObject($"FoodPoint_{pointIndex:00}");
                    Transform point = pointObject.transform;
                    point.SetParent(root, true);

                    Vector3 localOffset;
                    if (pointCount == 4)
                    {
                        Vector3[] offsets =
                        {
                            new Vector3(0f, 0f, 0.32f),
                            new Vector3(0f, 0f, -0.32f),
                            new Vector3(-0.32f, 0f, 0f),
                            new Vector3(0.32f, 0f, 0f)
                        };
                        localOffset = offsets[pointIndex];
                    }
                    else
                    {
                        int column = pointIndex % 3;
                        float x = (column - 1) * 0.3f;
                        float z = pointIndex < 3 ? 0.32f : -0.32f;
                        localOffset = new Vector3(x, 0f, z);
                    }

                    point.position = new Vector3(
                        bounds.center.x,
                        bounds.max.y + 0.035f,
                        bounds.center.z) +
                        table.transform.TransformDirection(localOffset);
                    point.rotation = table.transform.rotation;
                    created++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            EditorPrefs.SetBool(FoodPointPendingKey, false);
            Debug.Log($"[FoodPoint] VRSimulationScene에 {created}개 생성 완료");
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
