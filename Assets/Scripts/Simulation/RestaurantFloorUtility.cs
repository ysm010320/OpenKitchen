using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 식당 타일/바닥 메시 기준으로 손님 발 위치에 쓸 바닥 높이를 계산합니다.
    /// 씬 Floor 오브젝트는 입구와 멀리 떨어져 있어 기존 탐색 방식이 잘못된 높이를 반환했습니다.
    /// </summary>
    public static class RestaurantFloorUtility
    {
        private static Transform restaurantRoot;
        private static Renderer[] cachedFloorRenderers;
        private static int cacheFrame = -1;

        public static float GetFloorHeightAt(Vector3 position, float samplePadding = 0.35f)
        {
            return ResolveFloorHeight(
                position,
                null,
                samplePadding
            );
        }

        public static float ResolveFloorHeight(
            Vector3 position,
            GuestPlacementSettings settings,
            float samplePadding = 0.35f
        )
        {
            GuestPlacementSettings placement =
                settings ?? GuestPlacementSettings.Default;

            if (placement.useManualFloorHeight)
            {
                return placement.manualFloorHeight + placement.footSnapYOffset;
            }

            float detectedHeight = TryDetectFloorHeight(position, samplePadding);
            if (!float.IsNegativeInfinity(detectedHeight))
            {
                return detectedHeight + placement.footSnapYOffset;
            }

            return GetFallbackFloorHeight(position, placement) +
                placement.footSnapYOffset;
        }

        private static float TryDetectFloorHeight(Vector3 position, float samplePadding)
        {
            float raycastHeight = SampleFromRaycast(position);
            if (!float.IsNegativeInfinity(raycastHeight))
            {
                return raycastHeight;
            }

            float rendererHeight = SampleFromFloorRenderers(position, samplePadding);
            if (!float.IsNegativeInfinity(rendererHeight))
            {
                return rendererHeight;
            }

            float nearbySurfaceHeight = SampleFromNearbyFurniture(position);
            if (!float.IsNegativeInfinity(nearbySurfaceHeight))
            {
                return nearbySurfaceHeight;
            }

            GameObject floor = GameObject.Find("Floor");
            if (floor != null)
            {
                Collider floorCollider = floor.GetComponent<Collider>();
                if (floorCollider != null &&
                    HorizontalDistance(floorCollider.bounds.center, position) < 8f)
                {
                    return floorCollider.bounds.max.y;
                }

                Renderer floorRenderer = floor.GetComponent<Renderer>();
                if (floorRenderer != null &&
                    HorizontalDistance(floorRenderer.bounds.center, position) < 8f)
                {
                    return floorRenderer.bounds.max.y;
                }
            }

            return float.NegativeInfinity;
        }

        private static float GetFallbackFloorHeight(
            Vector3 position,
            GuestPlacementSettings placement
        )
        {
            Transform spawnPoint = FindGuestSpawnPoint();
            if (spawnPoint != null)
            {
                float distanceToSpawn = HorizontalDistance(
                    spawnPoint.position,
                    position
                );
                if (distanceToSpawn <= placement.spawnZoneRadius)
                {
                    return placement.spawnAreaFloorHeight;
                }
            }

            return placement.diningAreaFloorHeight;
        }

        private static Transform FindGuestSpawnPoint()
        {
            GameObject spawnObject = GameObject.Find("GuestSpawnPoint");
            return spawnObject != null ? spawnObject.transform : null;
        }

        private static float SampleFromRaycast(Vector3 position)
        {
            Vector3 rayOrigin = new Vector3(position.x, position.y + 10f, position.z);
            RaycastHit[] hits = Physics.RaycastAll(
                rayOrigin,
                Vector3.down,
                50f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );

            float bestFloorY = float.NegativeInfinity;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                if (
                    hit.normal.y < 0.5f ||
                    !IsFloorLikeName(hit.collider.gameObject.name)
                )
                {
                    continue;
                }

                if (hit.point.y > bestFloorY)
                {
                    bestFloorY = hit.point.y;
                }
            }

            return bestFloorY;
        }

        private static float SampleFromFloorRenderers(Vector3 position, float samplePadding)
        {
            EnsureFloorRendererCache();

            float bestFloorY = float.NegativeInfinity;
            float bestDistance = float.PositiveInfinity;

            foreach (Renderer renderer in cachedFloorRenderers)
            {
                if (renderer == null || !renderer.enabled) continue;

                Bounds bounds = renderer.bounds;
                if (!IsFlatSurface(bounds)) continue;
                if (!ContainsHorizontal(bounds, position, samplePadding)) continue;

                float distance = HorizontalDistance(bounds.center, position);
                if (distance < bestDistance ||
                    (Mathf.Approximately(distance, bestDistance) && bounds.max.y > bestFloorY))
                {
                    bestDistance = distance;
                    bestFloorY = bounds.max.y;
                }
            }

            return bestFloorY;
        }

        private static float SampleFromNearbyFurniture(Vector3 position)
        {
            EnsureRestaurantRoot();

            if (restaurantRoot == null)
            {
                return float.NegativeInfinity;
            }

            float bestFloorY = float.NegativeInfinity;
            float bestDistance = 6f;

            Renderer[] renderers = restaurantRoot.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || !renderer.enabled) continue;

                string objectName = renderer.gameObject.name;
                if (!objectName.Contains("Chair") &&
                    !objectName.Contains("Table") &&
                    !objectName.Contains("Plate"))
                {
                    continue;
                }

                Bounds bounds = renderer.bounds;
                float distance = HorizontalDistance(bounds.center, position);
                if (distance > bestDistance) continue;

                float candidate = bounds.min.y;
                if (candidate > bestFloorY)
                {
                    bestFloorY = candidate;
                }
            }

            return bestFloorY;
        }

        private static void EnsureRestaurantRoot()
        {
            if (restaurantRoot != null) return;

            GameObject props = GameObject.Find("Resturant Props");
            if (props == null)
            {
                props = GameObject.Find("Restaurant Props");
            }

            if (props != null)
            {
                restaurantRoot = props.transform;
                return;
            }

            GameObject restaurant = GameObject.Find("Resturant");
            if (restaurant == null)
            {
                restaurant = GameObject.Find("Restaurant");
            }

            restaurantRoot = restaurant != null ? restaurant.transform : null;
        }

        private static void EnsureFloorRendererCache()
        {
            if (cacheFrame == Time.frameCount && cachedFloorRenderers != null)
            {
                return;
            }

            cacheFrame = Time.frameCount;
            EnsureRestaurantRoot();

            if (restaurantRoot != null)
            {
                Renderer[] scopedRenderers =
                    restaurantRoot.GetComponentsInChildren<Renderer>(true);
                cachedFloorRenderers = System.Array.FindAll(
                    scopedRenderers,
                    renderer =>
                        renderer != null &&
                        IsFloorLikeName(renderer.gameObject.name) &&
                        IsFlatSurface(renderer.bounds)
                );
                return;
            }

            Renderer[] allRenderers = Object.FindObjectsByType<Renderer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );
            cachedFloorRenderers = System.Array.FindAll(
                allRenderers,
                renderer =>
                    renderer != null &&
                    IsFloorLikeName(renderer.gameObject.name) &&
                    IsFlatSurface(renderer.bounds)
            );
        }

        private static bool IsFloorLikeName(string objectName)
        {
            return objectName.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   objectName.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   objectName.IndexOf("Tile", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   objectName.Contains("MCS_F");
        }

        private static bool IsFlatSurface(Bounds bounds)
        {
            return bounds.size.y <= 0.2f &&
                   (bounds.size.x >= 1.2f || bounds.size.z >= 1.2f);
        }

        private static bool ContainsHorizontal(
            Bounds bounds,
            Vector3 position,
            float padding
        )
        {
            return position.x >= bounds.min.x - padding &&
                   position.x <= bounds.max.x + padding &&
                   position.z >= bounds.min.z - padding &&
                   position.z <= bounds.max.z + padding;
        }

        private static float HorizontalDistance(Vector3 first, Vector3 second)
        {
            first.y = 0f;
            second.y = 0f;
            return Vector3.Distance(first, second);
        }
    }
}
