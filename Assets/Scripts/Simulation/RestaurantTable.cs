using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Simulation
{
    /// <summary>자동 생성된 좌석과 씬의 실제 의자를 연결했음.</summary>
    public class ChairSeatAnchor : MonoBehaviour
    {
        public Transform chair;
        public Vector3 chairRestPosition;
    }

    /// <summary>
    /// 씬에 배치된 Table_0~Table_6의 좌석과 팀 단위 점유 상태입니다.
    /// 좌석 표식이 없으면 테이블 종류에 맞춰 런타임에 자동 생성합니다.
    /// </summary>
    public class RestaurantTable : MonoBehaviour
    {
        private const float MaxControllerOrderDistance = 10f;

        public int tableId;
        public int capacity = 4;
        public List<Transform> seats = new List<Transform>();
        [Tooltip("좌석 번호와 같은 인덱스의 손님 앞 음식 배치 위치입니다.")]
        public List<Transform> foodPoints = new List<Transform>();

        private GuestPlacementSettings placementSettings = GuestPlacementSettings.Default;

        private GuestPlacementSettings Placement =>
            placementSettings ?? GuestPlacementSettings.Default;

        /// <summary>SimulationRunner 인스펙터 튜닝 값을 좌석 위치에 반영했음.</summary>
        public void ApplyPlacementSettings(GuestPlacementSettings settings)
        {
            placementSettings = settings ?? GuestPlacementSettings.Default;
            RefreshSeatPositions();
        }

        public bool IsOccupied { get; private set; }
        public bool OrderRequested { get; private set; }
        public bool HasTakenOrder { get; set; }

        private GameObject orderCanvasObject;

        public void Initialize(int id, int seatCapacity)
        {
            tableId = id;
            capacity = Mathf.Max(1, seatCapacity);

            if (seats.Count == 0)
            {
                CreateSeatPoints();
            }

            // 실제 의자가 발견된 테이블은 눈에 보이는 좌석 수만 수용합니다.
            // 테이블 위에 생성되는 가상 좌석으로 손님을 배치하지 않습니다.
            if (seats.Count > 0)
            {
                capacity = Mathf.Min(capacity, seats.Count);
            }

            CollectFoodPoints();
            if (foodPoints.Count == 0)
            {
                CreateRuntimeFoodPoints();
            }
        }

        public bool CanFit(int teamSize)
        {
            return !IsOccupied && teamSize > 0 &&
                   teamSize <= capacity && teamSize <= seats.Count;
        }

        public void Reserve()
        {
            IsOccupied = true;
        }

        public void Release()
        {
            IsOccupied = false;
            OrderRequested = false;
            HasTakenOrder = false;

            if (orderCanvasObject != null)
            {
                Destroy(orderCanvasObject);
                orderCanvasObject = null;
            }

            Canvas[] tableCanvases = GetComponentsInChildren<Canvas>(true);
            foreach (Canvas tableCanvas in tableCanvases)
            {
                if (tableCanvas == null || tableCanvas.gameObject == gameObject) continue;
                string canvasName = tableCanvas.gameObject.name;
                if (canvasName.Contains("Bubble") ||
                    canvasName.Contains("Order") ||
                    canvasName.Contains("TableStatus"))
                    Destroy(tableCanvas.gameObject);
            }
        }

        public void ShowOrderButton(Font koreanFont)
        {
            if (orderCanvasObject != null)
            {
                orderCanvasObject.SetActive(true);
                return;
            }

            orderCanvasObject = new GameObject("OrderBubble");
            orderCanvasObject.transform.SetParent(transform, false);
            orderCanvasObject.transform.localPosition = new Vector3(0f, 2f, 0f);
            orderCanvasObject.transform.localScale = Vector3.one * 0.004f;

            Canvas canvas = orderCanvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            orderCanvasObject.AddComponent<GraphicRaycaster>();
            orderCanvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            BoxCollider touchCollider =
                orderCanvasObject.AddComponent<BoxCollider>();
            touchCollider.isTrigger = true;
            touchCollider.size = new Vector3(220f, 100f, 20f);

            TouchOrderTrigger touchTrigger =
                orderCanvasObject.AddComponent<TouchOrderTrigger>();
            touchTrigger.table = this;

            RectTransform canvasRect =
                orderCanvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(220f, 100f);

            GameObject buttonObject = new GameObject("OrderButton");
            buttonObject.transform.SetParent(orderCanvasObject.transform, false);
            RectTransform buttonRect = buttonObject.AddComponent<RectTransform>();
            buttonRect.anchorMin = Vector2.zero;
            buttonRect.anchorMax = Vector2.one;
            buttonRect.offsetMin = Vector2.zero;
            buttonRect.offsetMax = Vector2.zero;

            Image image = buttonObject.AddComponent<Image>();
            image.color = new Color(1f, 0.95f, 0.75f, 0.98f);

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(RequestOrder);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(buttonObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textObject.AddComponent<Text>();
            text.font = koreanFont;
            text.text = "주문";
            text.fontSize = 48;
            text.color = Color.black;
            text.alignment = TextAnchor.MiddleCenter;
        }

        public void ConsumeOrderRequest()
        {
            OrderRequested = false;
        }

        public void TryRequestOrder()
        {
            if (
                Camera.main != null &&
                Vector3.Distance(
                    Camera.main.transform.position,
                    transform.position
                ) > MaxControllerOrderDistance
            )
            {
                return;
            }

            OrderRequested = true;

            if (orderCanvasObject != null)
            {
                orderCanvasObject.SetActive(false);
            }
        }

        private void RequestOrder()
        {
            TryRequestOrder();
        }

        private void LateUpdate()
        {
            if (orderCanvasObject == null || Camera.main == null)
            {
                return;
            }

            Vector3 direction =
                orderCanvasObject.transform.position - Camera.main.transform.position;

            if (direction.sqrMagnitude > 0.001f)
            {
                orderCanvasObject.transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        public Transform GetSeat(int index)
        {
            return index >= 0 && index < seats.Count ? seats[index] : null;
        }

        public Transform GetFoodPoint(int index)
        {
            CollectFoodPoints();
            return index >= 0 && index < foodPoints.Count
                ? foodPoints[index]
                : null;
        }

        private void CollectFoodPoints()
        {
            Transform root = transform.Find("FoodPoints");
            if (root == null) return;

            foodPoints.RemoveAll(point => point == null);
            for (int i = 0; i < root.childCount; i++)
            {
                Transform point = root.GetChild(i);
                if (!foodPoints.Contains(point)) foodPoints.Add(point);
            }

            foodPoints.Sort((left, right) =>
                string.CompareOrdinal(left.name, right.name));
        }

        /// <summary>
        /// 구형 씬에 FoodPoints가 없을 때만 임시 위치를 만듭니다.
        /// 새 씬에는 편집 가능한 FoodPoints를 저장해 이 경로를 사용하지 않습니다.
        /// </summary>
        private void CreateRuntimeFoodPoints()
        {
            GameObject rootObject = new GameObject("FoodPoints");
            rootObject.transform.SetParent(transform, false);

            int count = Mathf.Max(1, seats.Count);
            for (int i = 0; i < count; i++)
            {
                GameObject pointObject = new GameObject($"FoodPoint_{i:00}");
                Transform point = pointObject.transform;
                point.SetParent(rootObject.transform, false);

                Transform seat = GetSeat(i);
                if (seat != null)
                {
                    Vector3 direction = seat.position - transform.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.001f) direction.Normalize();
                    point.position = transform.position + direction * 0.35f +
                                     Vector3.up * 0.9f;
                    point.rotation = Quaternion.LookRotation(-direction, Vector3.up);
                }

                foodPoints.Add(point);
            }
        }

        /// <summary>이미 만들어진 좌석 포인트 위치를 현재 튜닝 값으로 다시 계산했음.</summary>
        private void RefreshSeatPositions()
        {
            foreach (Transform seat in seats)
            {
                if (seat == null) continue;

                ChairSeatAnchor anchor = seat.GetComponent<ChairSeatAnchor>();
                if (anchor == null || anchor.chair == null) continue;

                Transform chair = anchor.chair;
                Vector3 towardTable = transform.position - chair.position;
                towardTable.y = 0f;
                if (towardTable.sqrMagnitude < 0.001f) continue;
                towardTable.Normalize();

                seat.position =
                    GetChairCollisionCenter(chair, Placement.chairSeatSurfaceRatio) +
                    Vector3.up * Placement.seatHeightOffset +
                    towardTable * Placement.seatTowardTableOffset;
                seat.rotation = Quaternion.LookRotation(towardTable);
            }
        }

        private void CreateSeatPoints()
        {
            Transform root = transform.Find("SeatPoints");
            if (root == null)
            {
                GameObject rootObject = new GameObject("SeatPoints");
                rootObject.transform.SetParent(transform, false);
                root = rootObject.transform;
            }

            CreateSeatPointsFromNearbyChairs(root);

            // 실제 의자가 하나라도 있으면 부족한 자리를 가상 좌표로 채우지 않습니다.
            if (seats.Count > 0)
            {
                return;
            }

            bool longTable = capacity > 4;

            for (int i = seats.Count; i < capacity; i++)
            {
                GameObject seatObject = new GameObject($"Seat_{i}");
                Transform seat = seatObject.transform;
                seat.SetParent(root, false);

                if (longTable)
                {
                    int sideIndex = i % 3;
                    float x = (sideIndex - 1) * 1.25f;
                    float z = i < 3 ? 1.15f : -1.15f;
                    seat.localPosition = new Vector3(x, 0f, z);
                }
                else
                {
                    Vector3[] positions =
                    {
                        new Vector3(0f, 0f, 1.15f),
                        new Vector3(0f, 0f, -1.15f),
                        new Vector3(-1.15f, 0f, 0f),
                        new Vector3(1.15f, 0f, 0f)
                    };
                    seat.localPosition = positions[i];
                }

                Vector3 lookDirection = -seat.localPosition;
                lookDirection.y = 0f;
                seat.localRotation = Quaternion.LookRotation(lookDirection);
                seats.Add(seat);
            }
        }

        /// <summary>테이블 주변의 실제 의자를 찾아 앉기 시작 위치와 방향을 만들었음.</summary>
        private void CreateSeatPointsFromNearbyChairs(Transform root)
        {
            GameObject restaurantProps = GameObject.Find("Resturant Props");
            if (restaurantProps == null)
            {
                restaurantProps = GameObject.Find("Restaurant Props");
            }

            Transform[] allTransforms = restaurantProps != null
                ? restaurantProps.GetComponentsInChildren<Transform>(true)
                : FindObjectsByType<Transform>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None
                );
            List<Transform> nearbyChairs = new List<Transform>();

            foreach (Transform candidate in allTransforms)
            {
                if (candidate == null || candidate == transform) continue;
                string candidateName = candidate.name;
                if (!candidateName.Contains("Chair") ||
                    candidateName.Contains("SeatPoint"))
                {
                    continue;
                }

                if (!IsClosestTableForChair(candidate.position))
                {
                    continue;
                }

                Vector3 difference = candidate.position - transform.position;
                difference.y = 0f;
                if (difference.sqrMagnitude <= 9f)
                {
                    bool sameChairAlreadyAdded = false;
                    foreach (Transform addedChair in nearbyChairs)
                    {
                        if (HorizontalDistanceSquared(
                            addedChair.position,
                            candidate.position
                        ) < 0.04f)
                        {
                            sameChairAlreadyAdded = true;
                            break;
                        }
                    }

                    if (!sameChairAlreadyAdded)
                    {
                        nearbyChairs.Add(candidate);
                    }
                }
            }

            nearbyChairs.Sort((left, right) =>
            {
                float leftDistance = HorizontalDistanceSquared(
                    left.position,
                    transform.position
                );
                float rightDistance = HorizontalDistanceSquared(
                    right.position,
                    transform.position
                );
                return leftDistance.CompareTo(rightDistance);
            });

            int chairCount = Mathf.Min(capacity, nearbyChairs.Count);
            for (int i = 0; i < chairCount; i++)
            {
                Transform chair = nearbyChairs[i];
                Vector3 towardTable = transform.position - chair.position;
                towardTable.y = 0f;
                if (towardTable.sqrMagnitude < 0.001f) continue;
                towardTable.Normalize();

                GameObject seatObject = new GameObject($"Seat_{i}_Chair");
                Transform seat = seatObject.transform;
                seat.SetParent(root, true);
                seat.position =
                    GetChairCollisionCenter(chair, Placement.chairSeatSurfaceRatio) +
                    Vector3.up * Placement.seatHeightOffset +
                    towardTable * Placement.seatTowardTableOffset;
                seat.rotation = Quaternion.LookRotation(towardTable);
                ChairSeatAnchor anchor = seatObject.AddComponent<ChairSeatAnchor>();
                anchor.chair = chair;
                anchor.chairRestPosition = chair.position;
                seats.Add(seat);
            }
        }

        /// <summary>한 의자가 여러 테이블에 중복 배정되지 않도록 가장 가까운 Table만 허용했음.</summary>
        private bool IsClosestTableForChair(Vector3 chairPosition)
        {
            Transform closestTable = null;
            float closestDistance = float.PositiveInfinity;

            for (int id = 0; id <= 6; id++)
            {
                GameObject tableObject = GameObject.Find($"Table_{id}");
                if (tableObject == null) continue;

                float distance = HorizontalDistanceSquared(
                    chairPosition,
                    tableObject.transform.position
                );
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestTable = tableObject.transform;
                }
            }

            return closestTable == null || closestTable == transform;
        }

        /// <summary>의자 렌더러를 감싸는 충돌 박스를 만들고 실제 좌석 중심을 반환했음.</summary>
        private static Vector3 GetChairCollisionCenter(
            Transform chair,
            float chairSeatSurfaceRatio
        )
        {
            Renderer[] renderers = chair.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds chairBounds = new Bounds(chair.position, Vector3.one);

            foreach (Renderer chairRenderer in renderers)
            {
                if (chairRenderer == null) continue;
                if (!hasBounds)
                {
                    chairBounds = chairRenderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    chairBounds.Encapsulate(chairRenderer.bounds);
                }
            }

            if (!hasBounds) return chair.position;

            BoxCollider collision = chair.GetComponent<BoxCollider>();
            if (collision == null)
            {
                collision = chair.gameObject.AddComponent<BoxCollider>();
                collision.center = chair.InverseTransformPoint(chairBounds.center);
                Vector3 scale = chair.lossyScale;
                collision.size = new Vector3(
                    chairBounds.size.x / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
                    chairBounds.size.y / Mathf.Max(0.001f, Mathf.Abs(scale.y)),
                    chairBounds.size.z / Mathf.Max(0.001f, Mathf.Abs(scale.z))
                );
            }

            Rigidbody chairBody = chair.GetComponent<Rigidbody>();
            if (chairBody == null)
            {
                chairBody = chair.gameObject.AddComponent<Rigidbody>();
            }
            chairBody.isKinematic = true;
            chairBody.useGravity = false;
            chairBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            Vector3 seatCenter = collision.bounds.center;
            seatCenter.y =
                collision.bounds.min.y +
                collision.bounds.size.y * chairSeatSurfaceRatio;
            return seatCenter;
        }

        private static float HorizontalDistanceSquared(Vector3 first, Vector3 second)
        {
            Vector3 difference = first - second;
            difference.y = 0f;
            return difference.sqrMagnitude;
        }

        /// <summary>의자 중심을 사용하되 몸통이 테이블 경계 안으로 들어가지 않게 제한했음.</summary>
        private Vector3 GetSafeSeatPosition(
            Vector3 chairCenter,
            Vector3 towardTable
        )
        {
            Renderer[] tableRenderers = GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds tableBounds = new Bounds(transform.position, Vector3.one);

            foreach (Renderer tableRenderer in tableRenderers)
            {
                if (tableRenderer == null) continue;
                if (!hasBounds)
                {
                    tableBounds = tableRenderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    tableBounds.Encapsulate(tableRenderer.bounds);
                }
            }

            if (!hasBounds) return chairCenter;

            Vector3 awayFromTable = -towardTable;
            awayFromTable.y = 0f;
            awayFromTable.Normalize();

            float tableRadius =
                Mathf.Abs(awayFromTable.x) * tableBounds.extents.x +
                Mathf.Abs(awayFromTable.z) * tableBounds.extents.z;
            float safeDistance = tableRadius + 0.34f;
            Vector3 fromTable = chairCenter - tableBounds.center;
            fromTable.y = 0f;
            float currentDistance = Vector3.Dot(fromTable, awayFromTable);

            if (currentDistance < safeDistance)
            {
                Vector3 safePosition =
                    tableBounds.center + awayFromTable * safeDistance;
                safePosition.y = chairCenter.y;
                return safePosition;
            }

            return chairCenter;
        }
    }
}
