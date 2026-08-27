using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 식당 바닥 타일(SM_MCS_F 등)에 MeshCollider를 붙여
    /// 손님이 중력으로 실제 바닥에 서도록 합니다.
    /// </summary>
    public static class RestaurantFloorColliderBuilder
    {
        private static bool collidersEnsured;
        private static bool obstacleCollidersEnsured;

        public static int EnsureRestaurantFloorColliders()
        {
            if (collidersEnsured)
            {
                return 0;
            }

            Transform root = FindRestaurantRoot();
            if (root == null)
            {
                Debug.LogWarning(
                    "[RestaurantFloor] Resturant Props / Resturant 루트를 찾지 못했습니다."
                );
                return 0;
            }

            int addedCount = 0;
            MeshFilter[] meshFilters =
                root.GetComponentsInChildren<MeshFilter>(true);

            foreach (MeshFilter meshFilter in meshFilters)
            {
                if (meshFilter == null || meshFilter.sharedMesh == null)
                {
                    continue;
                }

                GameObject floorObject = meshFilter.gameObject;
                if (!IsRestaurantFloorObject(floorObject))
                {
                    continue;
                }

                if (floorObject.GetComponent<Collider>() != null)
                {
                    continue;
                }

                MeshCollider meshCollider =
                    floorObject.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = meshFilter.sharedMesh;
                meshCollider.convex = false;

                addedCount++;
            }

            collidersEnsured = addedCount > 0 || meshFilters.Length > 0;
            Debug.Log(
                $"[RestaurantFloor] 바닥 콜라이더 {addedCount}개 추가 (root={root.name})"
            );
            return addedCount;
        }

        public static void ResetCache()
        {
            collidersEnsured = false;
            obstacleCollidersEnsured = false;
        }

        /// <summary>의자, 식탁, 주방 설비에 단순 박스 충돌체를 붙입니다.</summary>
        public static int EnsureRestaurantObstacleColliders()
        {
            if (obstacleCollidersEnsured) return 0;

            int addedCount = 0;
            Transform root = FindRestaurantRoot();
            if (root != null)
            {
                addedCount += AddMeshCollidersUnder(root);
            }

            for (int tableId = 0; tableId < 7; tableId++)
            {
                GameObject table = GameObject.Find($"Table_{tableId}");
                if (table != null && (root == null || !table.transform.IsChildOf(root)))
                {
                    addedCount += AddMeshCollidersUnder(table.transform);
                }
            }

            obstacleCollidersEnsured = true;
            Debug.Log($"[RestaurantCollision] 가구/주방 충돌체 {addedCount}개 추가");
            return addedCount;
        }

        /// <summary>1층 내부의 실제 렌더 메시마다 정확한 정적 충돌체를 생성합니다.</summary>
        private static int AddMeshCollidersUnder(Transform root)
        {
            int added = 0;
            MeshFilter[] meshes = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter meshFilter in meshes)
            {
                if (meshFilter == null || meshFilter.sharedMesh == null ||
                    meshFilter.GetComponent<Collider>() != null)
                {
                    continue;
                }

                MeshCollider collider = meshFilter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = meshFilter.sharedMesh;
                collider.convex = false;
                collider.isTrigger = false;
                added++;
            }
            return added;
        }

        private static bool IsObstacleObject(string objectName)
        {
            string lower = objectName.ToLowerInvariant();
            return lower.Contains("chair") || lower.Contains("table") ||
                   lower.Contains("counter") || lower.Contains("kitchen") ||
                   lower.Contains("stove") || lower.Contains("oven") ||
                   lower.Contains("fridge") || lower.Contains("cabinet") ||
                   lower.Contains("sink") || lower.Contains("wall");
        }

        private static bool HasObstacleAncestor(Transform candidate, Transform stop)
        {
            Transform parent = candidate.parent;
            while (parent != null && parent != stop)
            {
                if (IsObstacleObject(parent.name)) return true;
                parent = parent.parent;
            }
            return false;
        }

        private static bool AddBoundsCollider(Transform target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return false;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            Vector3 scale = target.lossyScale;
            scale = new Vector3(
                Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
                Mathf.Max(0.0001f, Mathf.Abs(scale.y)),
                Mathf.Max(0.0001f, Mathf.Abs(scale.z)));

            BoxCollider collider = target.gameObject.AddComponent<BoxCollider>();
            collider.center = target.InverseTransformPoint(bounds.center);
            collider.size = new Vector3(
                bounds.size.x / scale.x,
                bounds.size.y / scale.y,
                bounds.size.z / scale.z);
            collider.isTrigger = false;
            return true;
        }

        private static Transform FindRestaurantRoot()
        {
            GameObject props = GameObject.Find("Resturant Props");
            if (props == null)
            {
                props = GameObject.Find("Restaurant Props");
            }

            if (props != null)
            {
                return props.transform;
            }

            GameObject restaurant = GameObject.Find("Resturant");
            if (restaurant == null)
            {
                restaurant = GameObject.Find("Restaurant");
            }

            return restaurant != null ? restaurant.transform : null;
        }

        private static bool IsRestaurantFloorObject(GameObject floorObject)
        {
            string objectName = floorObject.name;
            if (objectName.Contains("Chair") ||
                objectName.Contains("Table") ||
                objectName.Contains("Wall") ||
                objectName.Contains("Ceiling"))
            {
                return false;
            }

            return objectName.Contains("MCS_F") ||
                   objectName.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   objectName.IndexOf("Tile", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   objectName.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
