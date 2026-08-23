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
