using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Unity.XR.CoreUtils;

namespace Simulation
{
    public partial class SimulationRunner
    {
        private const int KitchenReadyPlateCount = 5;
        private const float KitchenReadyFoodLift = 0.009f;
        private static readonly string[] GuestFarewellLines =
        {
            "잘 먹었습니다!",
            "오 맛있었어요!",
            "담에 또 올께요!"
        };
        private const float GuestFarewellLineDuration = 1.6f;
        private static readonly Vector3[] KitchenReadyPlateLocalPositions =
        {
            new Vector3(3.201f, -0.106f, 1.711f),
            new Vector3(3.201f, -0.106f, 2.178f),
            new Vector3(3.201f, -0.106f, 2.690f),
            new Vector3(3.201f, -0.106f, 3.139f),
            new Vector3(3.201f, -0.106f, 3.616f)
        };
        private readonly List<Transform> kitchenReadyPlateSlots =
            new List<Transform>();
        private readonly Queue<(TableOrderData order, FoodOrderUnit unit)>
            waitingReadyFoodUnits =
                new Queue<(TableOrderData order, FoodOrderUnit unit)>();
        private readonly Dictionary<int, GameObject> tableOrderPanelObjects =
            new Dictionary<int, GameObject>();
        private readonly Dictionary<int, Text> tableOrderPanelTexts =
            new Dictionary<int, Text>();
        private readonly Dictionary<int, Image> tableOrderPanelFills =
            new Dictionary<int, Image>();
        private GameObject simulationDashboardObject;
        private Text simulationDashboardTitle;
        private Text simulationDashboardBody;
        private Image simulationDashboardBackground;

        /// <summary>주문에 포함된 요리마다 각각의 조리 코루틴을 시작합니다.</summary>
        private void StartCookingOrder(TableOrderData order)
        {
            if (order == null)
            {
                return;
            }

            order.cookingStartedAt = Time.time;

            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null) continue;
                StartCoroutine(CookSingleUnit(order, unit));
            }
        }

        private IEnumerator CookSingleUnit(TableOrderData order, FoodOrderUnit unit)
        {
            if (unit == null || unit.isCooking || unit.isReady)
            {
                yield break;
            }

            unit.cookElapsed = 0f;
            unit.isCooking = true;
            unit.isReady = false;

            Debug.Log(
                $"[Cooking] Table_{order.tableId} {unit.menuName} " +
                $"조리 시작 ({unit.cookDuration:0.#}초)"
            );

            while (unit.cookElapsed < unit.cookDuration)
            {
                unit.cookElapsed += Time.deltaTime;
                yield return null;
            }

            unit.cookElapsed = unit.cookDuration;
            unit.isCooking = false;
            unit.isReady = true;
            CreateReadyFoodForUnit(order, unit);

            Debug.Log(
                $"[Cooking] Table_{order.tableId} {unit.menuName} 완료"
            );
        }

        private void CreateReadyFoodForUnit(TableOrderData order, FoodOrderUnit unit)
        {
            if (order == null || unit == null || unit.foodObject != null)
            {
                return;
            }

            int kitchenSlot = GetFreeKitchenReadyPlateSlot();
            if (kitchenSlot < 0)
            {
                if (!waitingReadyFoodUnits.Contains((order, unit)))
                    waitingReadyFoodUnits.Enqueue((order, unit));
                Debug.Log($"[Cooking] Table_{order.tableId} 완성 음식 접시 대기 중");
                return;
            }

            GameObject food;
            string menu = unit.menuName ?? "메뉴";

            GameObject mappedPrefab = GetFoodPrefab(menu);

            if (mappedPrefab != null)
            {
                food = Instantiate(mappedPrefab);
            }
            else
            {
                food = CreateMenuVisual(menu);
            }

            food.name = $"ReadyFood_Table_{order.tableId}_Seat_{unit.guestSeatIndex}_{menu}";

            Bounds foodBounds = GetRendererBounds(food);
            Transform readyPlate = kitchenReadyPlateSlots[kitchenSlot];
            Vector3 readyFoodPosition = readyPlate.position +
                                        Vector3.up *
                                        (KitchenReadyFoodLift + foodSpawnHeightOffset);
            food.transform.position += new Vector3(
                readyFoodPosition.x - foodBounds.center.x,
                readyFoodPosition.y - foodBounds.min.y,
                readyFoodPosition.z - foodBounds.center.z);
            foodBounds = GetRendererBounds(food);
            SphereCollider touchCollider =
                food.GetComponent<SphereCollider>();

            if (touchCollider == null)
            {
                touchCollider = food.AddComponent<SphereCollider>();
            }

            touchCollider.isTrigger = true;
            touchCollider.center =
                food.transform.InverseTransformPoint(foodBounds.center);

            float largestScale = Mathf.Max(
                Mathf.Abs(food.transform.lossyScale.x),
                Mathf.Abs(food.transform.lossyScale.y),
                Mathf.Abs(food.transform.lossyScale.z)
            );

            touchCollider.radius =
                foodBounds.extents.magnitude / Mathf.Max(0.001f, largestScale);

            ReadyFoodItem item = food.GetComponent<ReadyFoodItem>();
            if (item == null)
            {
                item = food.AddComponent<ReadyFoodItem>();
            }

            item.runner = this;
            item.tableId = order.tableId;
            item.unit = unit;

            Collider[] foodColliders =
                food.GetComponentsInChildren<Collider>(true);

            foreach (Collider foodCollider in foodColliders)
            {
                ReadyFoodItem colliderItem =
                    foodCollider.GetComponent<ReadyFoodItem>();

                if (colliderItem == null)
                {
                    colliderItem =
                        foodCollider.gameObject.AddComponent<ReadyFoodItem>();
                }

                colliderItem.runner = this;
                colliderItem.tableId = order.tableId;
                colliderItem.unit = unit;
            }

            CreateFoodPickupButton(food.transform, menu, order.tableId, unit);

            XRSimpleInteractable interactable = food.GetComponent<XRSimpleInteractable>();
            if (interactable == null)
            {
                interactable = food.AddComponent<XRSimpleInteractable>();
            }
            int pickupTableId = order.tableId;
            interactable.selectEntered.AddListener(args =>
                PickupTableOrder(
                    pickupTableId,
                    unit,
                    FindHandRoot(args.interactorObject.transform)));

            unit.foodObject = food;
            unit.readyKitchenSlotIndex = kitchenSlot;
        }

        private int GetFreeKitchenReadyPlateSlot()
        {
            EnsureKitchenReadyPlateSlots();
            for (int slot = 0; slot < kitchenReadyPlateSlots.Count; slot++)
            {
                bool occupied = false;
                foreach (TableOrderData order in tableOrders.Values)
                {
                    if (order == null) continue;
                    foreach (FoodOrderUnit unit in order.units)
                    {
                        if (unit != null && unit.foodObject != null &&
                            unit.readyKitchenSlotIndex == slot)
                        {
                            occupied = true;
                            break;
                        }
                    }
                    if (occupied) break;
                }
                if (!occupied) return slot;
            }
            return -1;
        }

        private void EnsureKitchenReadyPlateSlots()
        {
            kitchenReadyPlateSlots.RemoveAll(slot => slot == null);
            if (kitchenReadyPlateSlots.Count == KitchenReadyPlateCount) return;

            kitchenReadyPlateSlots.Clear();
            HashSet<Transform> uniquePlates = new HashSet<Transform>();
            foreach (Renderer renderer in FindObjectsByType<Renderer>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                Transform current = renderer.transform;
                while (current != null)
                {
                    if (current.name.StartsWith("SM_Plate_03_URP",
                            System.StringComparison.OrdinalIgnoreCase))
                    {
                        uniquePlates.Add(current);
                        break;
                    }
                    current = current.parent;
                }
            }

            // 같은 부모 아래에 사용자가 배치한 SM_Plate_03_URP 다섯 개만 사용합니다.
            // Local Position은 부모 기준이므로 서로 다른 가구/선반의 접시를 섞으면 안 됩니다.
            Dictionary<int, List<Transform>> plateGroups =
                new Dictionary<int, List<Transform>>();
            foreach (Transform plate in uniquePlates)
            {
                int parentId = plate.parent != null ? plate.parent.GetInstanceID() : 0;
                if (!plateGroups.TryGetValue(parentId, out List<Transform> group))
                {
                    group = new List<Transform>();
                    plateGroups.Add(parentId, group);
                }
                group.Add(plate);
            }

            foreach (List<Transform> group in plateGroups.Values)
            {
                List<Transform> matchedSlots = new List<Transform>();
                List<Transform> unmatchedPlates = new List<Transform>(group);
                foreach (Vector3 targetLocalPosition in KitchenReadyPlateLocalPositions)
                {
                    Transform matched = null;
                    float closestDistance = 0.03f;
                    foreach (Transform candidate in unmatchedPlates)
                    {
                        float distance = Vector3.Distance(
                            candidate.localPosition, targetLocalPosition);
                        if (distance <= closestDistance)
                        {
                            closestDistance = distance;
                            matched = candidate;
                        }
                    }

                    if (matched == null) break;
                    matchedSlots.Add(matched);
                    unmatchedPlates.Remove(matched);
                }

                if (matchedSlots.Count == KitchenReadyPlateCount)
                {
                    kitchenReadyPlateSlots.AddRange(matchedSlots);
                    Debug.Log(
                        "[Cooking] 지정한 주방 SM_Plate_03_URP 접시 5개를 " +
                        "완성 음식 슬롯으로 연결했습니다.");
                    return;
                }
            }

            // 엉뚱한 선반 접시에 생성하는 것보다 대기열에 유지하는 편이 안전합니다.
            Debug.LogError(
                "[Cooking] 지정 좌표의 SM_Plate_03_URP 접시 5개를 같은 부모에서 " +
                "찾지 못했습니다. 완성 음식은 잘못된 위치에 생성하지 않고 대기합니다.");
        }

        private void FillNextWaitingReadyFood()
        {
            while (waitingReadyFoodUnits.Count > 0)
            {
                if (GetFreeKitchenReadyPlateSlot() < 0) return;
                (TableOrderData order, FoodOrderUnit unit) next = waitingReadyFoodUnits.Dequeue();
                if (next.order == null || next.unit == null || next.unit.isServed ||
                    next.order.incidentFailed || next.unit.foodObject != null ||
                    !tableOrders.ContainsKey(next.order.tableId))
                    continue;
                CreateReadyFoodForUnit(next.order, next.unit);
                return;
            }
        }

        private void UpdateReadyFoodPickupInput()
        {
            if (
                (rightHandFood.isHolding && leftHandFood.isHolding) ||
                Camera.main == null
            )
            {
                return;
            }

            bool clicked = false;

#if ENABLE_LEGACY_INPUT_MANAGER
            clicked |= Input.GetMouseButtonDown(0);
#endif

#if ENABLE_INPUT_SYSTEM
            clicked |=
                UnityEngine.InputSystem.Mouse.current != null &&
                UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
#endif

            if (!clicked)
            {
                return;
            }

            Ray ray = Camera.main.ScreenPointToRay(
                new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f)
            );

            RaycastHit[] hits = Physics.RaycastAll(
                ray,
                6f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide
            );

            System.Array.Sort(
                hits,
                (left, right) => left.distance.CompareTo(right.distance)
            );

            foreach (RaycastHit hit in hits)
            {
                ReadyFoodItem item =
                    hit.collider.GetComponentInParent<ReadyFoodItem>();

                if (item == null)
                {
                    continue;
                }

                PickupTableOrder(item.tableId, item.unit);
                break;
            }
        }

        private Bounds GetRendererBounds(GameObject target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);

            if (renderers.Length == 0)
            {
                return new Bounds(target.transform.position, Vector3.one * 0.5f);
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        private float GetKitchenCounterTop()
        {
            if (kitchenCounter == null)
            {
                return foodSpawnPoint != null
                    ? foodSpawnPoint.position.y
                    : transform.position.y + 1f;
            }

            Renderer[] renderers =
                kitchenCounter.GetComponentsInChildren<Renderer>(true);

            if (renderers.Length == 0)
            {
                return kitchenCounter.transform.position.y + 1f;
            }

            float top = renderers[0].bounds.max.y;
            for (int i = 1; i < renderers.Length; i++)
            {
                top = Mathf.Max(top, renderers[i].bounds.max.y);
            }

            return top;
        }

        private float GetTableSurfaceTop(GameObject table)
        {
            float top = table.transform.position.y + 0.8f;
            bool found = false;

            foreach (Renderer renderer in table.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.GetComponentInParent<Canvas>() != null ||
                    IsHeldFoodRenderer(renderer))
                {
                    continue;
                }

                top = found ? Mathf.Max(top, renderer.bounds.max.y) : renderer.bounds.max.y;
                found = true;
            }

            return top;
        }

        private bool IsHeldFoodRenderer(Renderer renderer)
        {
            return (rightHandFood.foodObj != null &&
                    renderer.transform.IsChildOf(rightHandFood.foodObj.transform)) ||
                   (leftHandFood.foodObj != null &&
                    renderer.transform.IsChildOf(leftHandFood.foodObj.transform));
        }

        private GameObject GetFoodPrefab(string menu)
        {
            if (string.IsNullOrWhiteSpace(menu)) return null;
            string normalizedMenu = menu.Trim().ToLowerInvariant();

            // Wizard 메뉴 표의 6개 항목을 우선 정확하게 매핑한다.
            if (menu.Contains("기본 치킨") || normalizedMenu.Contains("chickenprefab"))
            {
                return basicChickenFoodPrefab;
            }

            if (menu.Contains("버거") || normalizedMenu.Contains("burger"))
            {
                return burgerFoodPrefab;
            }

            if (menu.Contains("소고기") || menu.Contains("비프") ||
                normalizedMenu.Contains("beef"))
            {
                return beefDishFoodPrefab;
            }

            if (menu.Contains("치킨") || normalizedMenu.Contains("chicken"))
            {
                return chickenDishFoodPrefab != null
                    ? chickenDishFoodPrefab
                    : basicChickenFoodPrefab;
            }

            if (menu.Contains("생선") || menu.Contains("대구") ||
                normalizedMenu.Contains("fish") || normalizedMenu.Contains("cod"))
            {
                return fishDishFoodPrefab;
            }

            if (menu.Contains("문어") || normalizedMenu.Contains("octopus"))
            {
                return octopusDishFoodPrefab;
            }

            return null;
        }

        private GameObject CreateMenuVisual(string menu)
        {
            GameObject root = new GameObject(menu);
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plate.transform.SetParent(root.transform, false);
            plate.transform.localScale = new Vector3(0.45f, 0.04f, 0.45f);
            plate.GetComponent<Renderer>().material.color = Color.white;

            Color foodColor = new Color(0.85f, 0.45f, 0.15f);
            PrimitiveType shape = PrimitiveType.Cylinder;

            if (menu.Contains("피자"))
            {
                foodColor = new Color(1f, 0.55f, 0.12f);
            }
            else if (menu.Contains("파스타"))
            {
                foodColor = new Color(1f, 0.82f, 0.2f);
                shape = PrimitiveType.Sphere;
            }
            else if (menu.Contains("샐러드"))
            {
                foodColor = new Color(0.2f, 0.75f, 0.25f);
                shape = PrimitiveType.Sphere;
            }
            else if (menu.Contains("버거"))
            {
                foodColor = new Color(0.65f, 0.3f, 0.08f);
            }

            GameObject content = GameObject.CreatePrimitive(shape);
            content.transform.SetParent(root.transform, false);
            content.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            content.transform.localScale = new Vector3(0.32f, 0.1f, 0.32f);
            content.GetComponent<Renderer>().material.color = foodColor;
            return root;
        }

        private void CreateFoodPickupButton(
            Transform parent,
            string menu,
            int tableId,
            FoodOrderUnit unit
        )
        {
            GameObject canvasObject = new GameObject("FoodPickupButton");
            canvasObject.transform.SetParent(parent, false);
            canvasObject.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            canvasObject.transform.localScale = Vector3.one * 0.0035f;

            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 160;
            canvasObject.AddComponent<GraphicRaycaster>();
            canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            RectTransform rect = canvasObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(260f, 110f);

            Image image = canvasObject.AddComponent<Image>();
            image.color = new Color(1f, 0.55f, 0.12f, 0.98f);

            Button button = canvasObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => PickupTableOrder(tableId, unit));

            BoxCollider collider = canvasObject.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(260f, 110f, 18f);

            ReadyFoodItem pickup = canvasObject.AddComponent<ReadyFoodItem>();
            pickup.runner = this;
            pickup.tableId = tableId;
            pickup.unit = unit;
            canvasObject.AddComponent<FoodPickupButtonBillboard>();

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(canvasObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textObject.AddComponent<Text>();
            text.font = GetKoreanUIFont();
            text.text = $"집기  |  Table_{tableId}\n{menu}";
            text.fontSize = 32;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.black;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
        }

        private void UpdateTableOrderPanels()
        {
            foreach (KeyValuePair<int, TableOrderData> pair in tableOrders)
            {
                TableOrderData order = pair.Value;
                if (order == null || !tables.ContainsKey(order.tableId))
                {
                    continue;
                }

                EnsureTableOrderPanel(order.tableId);

                float progress = Mathf.Clamp01(order.Progress);
                string state = "조리 대기";

                if (order.isCooking)
                {
                    state = "조리 중";
                }
                else if (order.isReady)
                {
                    progress = 1f;
                    state = order.isServed ? "식사 중" : "서빙 대기";
                }

                if (order.isFinished)
                {
                    progress = 1f;
                    state = "완료";
                }

                tableOrderPanelFills[order.tableId].fillAmount = progress;
                tableOrderPanelTexts[order.tableId].text =
                    $"Table_{order.tableId}\n{order.BuildSummary(true)}\n{state}  {Mathf.RoundToInt(progress * 100f)}%";

                GameObject panel = tableOrderPanelObjects[order.tableId];
                if (Camera.main != null)
                {
                    Vector3 direction = panel.transform.position -
                        Camera.main.transform.position;
                    if (direction.sqrMagnitude > 0.001f)
                    {
                        panel.transform.rotation = Quaternion.LookRotation(direction);
                    }
                }
            }
        }

        private void UpdateSimulationDashboard()
        {
            EnsureSimulationDashboard();

            bool missionFailed = failedComplaintCount > 0;
            simulationDashboardTitle.text = missionFailed
                ? "미션 실패"
                : "레스토랑 운영 현황";
            simulationDashboardTitle.color = missionFailed
                ? new Color(1f, 0.35f, 0.35f)
                : new Color(0.35f, 0.85f, 1f);
            simulationDashboardBackground.color = missionFailed
                ? new Color(0.24f, 0.04f, 0.05f, 0.94f)
                : new Color(0.035f, 0.05f, 0.08f, 0.92f);

            System.Text.StringBuilder body = new System.Text.StringBuilder();
            body.AppendLine($"돌발상황  성공 {resolvedComplaintCount}  |  실패 {failedComplaintCount}");
            body.AppendLine("────────────────────");

            if (tableOrders.Count == 0)
            {
                body.AppendLine("아직 접수된 주문이 없습니다.");
            }
            else
            {
                List<int> tableIds = new List<int>(tableOrders.Keys);
                tableIds.Sort();
                foreach (int tableId in tableIds)
                {
                    TableOrderData order = tableOrders[tableId];
                    if (order == null)
                    {
                        continue;
                    }

                    int percent = Mathf.RoundToInt(Mathf.Clamp01(order.Progress) * 100f);
                    string state = order.isCooking ? $"조리 {percent}%" : "주문 접수";
                    if (order.isReady) state = order.isServed ? "식사 중" : "서빙 대기";
                    if (order.isFinished) state = "완료";
                    body.AppendLine($"Table_{tableId}  {order.BuildSummary(true)}  |  {state}");
                }
            }

            if (missionFailureMessages.Count > 0)
            {
                body.AppendLine("────────────────────");
                int first = Mathf.Max(0, missionFailureMessages.Count - 3);
                for (int i = first; i < missionFailureMessages.Count; i++)
                {
                    body.AppendLine($"실패: {missionFailureMessages[i]}");
                }
            }

            simulationDashboardBody.text = body.ToString();
        }

        private void EnsureSimulationDashboard()
        {
            if (simulationDashboardObject != null)
            {
                AttachDashboardToVrCamera();
                return;
            }

            simulationDashboardObject = new GameObject("SimulationDashboard");
            Canvas canvas = simulationDashboardObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 500;
            simulationDashboardObject.AddComponent<CanvasScaler>();
            simulationDashboardObject.AddComponent<
                UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();

            RectTransform canvasRect =
                simulationDashboardObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(430f, 330f);
            AttachDashboardToVrCamera();

            GameObject panel = new GameObject("Panel");
            panel.transform.SetParent(simulationDashboardObject.transform, false);
            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(20f, -20f);
            panelRect.sizeDelta = new Vector2(430f, 330f);
            simulationDashboardBackground = panel.AddComponent<Image>();
            simulationDashboardBackground.raycastTarget = false;

            GameObject titleObject = new GameObject("Title");
            titleObject.transform.SetParent(panel.transform, false);
            RectTransform titleRect = titleObject.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.04f, 0.82f);
            titleRect.anchorMax = new Vector2(0.96f, 0.97f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            simulationDashboardTitle = titleObject.AddComponent<Text>();
            simulationDashboardTitle.font = GetKoreanUIFont();
            simulationDashboardTitle.fontSize = 30;
            simulationDashboardTitle.fontStyle = FontStyle.Bold;
            simulationDashboardTitle.alignment = TextAnchor.MiddleLeft;
            simulationDashboardTitle.raycastTarget = false;

            GameObject bodyObject = new GameObject("Body");
            bodyObject.transform.SetParent(panel.transform, false);
            RectTransform bodyRect = bodyObject.AddComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0.04f, 0.05f);
            bodyRect.anchorMax = new Vector2(0.96f, 0.81f);
            bodyRect.offsetMin = Vector2.zero;
            bodyRect.offsetMax = Vector2.zero;
            simulationDashboardBody = bodyObject.AddComponent<Text>();
            simulationDashboardBody.font = GetKoreanUIFont();
            simulationDashboardBody.fontSize = 21;
            simulationDashboardBody.color = Color.white;
            simulationDashboardBody.alignment = TextAnchor.UpperLeft;
            simulationDashboardBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            simulationDashboardBody.verticalOverflow = VerticalWrapMode.Overflow;
            simulationDashboardBody.raycastTarget = false;
        }

        /// <summary>운영 현황을 HMD 시야 왼쪽 위에 고정해 이동 중에도 보이게 합니다.</summary>
        private void AttachDashboardToVrCamera()
        {
            if (simulationDashboardObject == null) return;

            XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(
                FindObjectsInactive.Exclude);
            Camera vrCamera = xrOrigin != null && xrOrigin.Camera != null
                ? xrOrigin.Camera
                : Camera.main;
            if (vrCamera == null) return;

            RectTransform dashboardRect =
                simulationDashboardObject.GetComponent<RectTransform>();
            if (dashboardRect.parent != vrCamera.transform)
            {
                dashboardRect.SetParent(vrCamera.transform, false);
            }

            dashboardRect.localPosition = new Vector3(-0.48f, -0.08f, 1.25f);
            dashboardRect.localRotation = Quaternion.identity;
            dashboardRect.localScale = Vector3.one * 0.00135f;
        }

        private void EnsureTableOrderPanel(int tableId)
        {
            if (tableOrderPanelObjects.ContainsKey(tableId))
            {
                return;
            }

            GameObject panel = new GameObject($"TableStatusPanel_{tableId}");
            panel.transform.SetParent(tables[tableId].transform, false);
            panel.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            panel.transform.localScale = Vector3.one * 0.0035f;

            Canvas canvas = panel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 120;
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.sizeDelta = new Vector2(300f, 160f);

            Image background = panel.AddComponent<Image>();
            background.color = new Color(0.06f, 0.08f, 0.12f, 0.94f);
            background.raycastTarget = false;

            GameObject fillObject = new GameObject("ProgressFill");
            fillObject.transform.SetParent(panel.transform, false);
            RectTransform fillRect = fillObject.AddComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0.05f, 0.06f);
            fillRect.anchorMax = new Vector2(0.95f, 0.22f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            Image fill = fillObject.AddComponent<Image>();
            fill.color = new Color(1f, 0.55f, 0.12f, 1f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.raycastTarget = false;

            GameObject textObject = new GameObject("StatusText");
            textObject.transform.SetParent(panel.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0.04f, 0.23f);
            textRect.anchorMax = new Vector2(0.96f, 0.96f);
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            Text text = textObject.AddComponent<Text>();
            text.font = GetKoreanUIFont();
            text.fontSize = 32;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;

            tableOrderPanelObjects[tableId] = panel;
            tableOrderPanelTexts[tableId] = text;
            tableOrderPanelFills[tableId] = fill;
        }

        private void UpdateHeldFoodTableContact()
        {
            CheckHandTableContact(rightHandFood);
            CheckHandTableContact(leftHandFood);
        }

        private void CheckHandTableContact(HeldFoodSlot slot)
        {
            if (slot == null || slot.orderTableId < 0 || slot.foodObj == null ||
                !tableOrders.ContainsKey(slot.orderTableId))
            {
                return;
            }

            TableOrderData order = tableOrders[slot.orderTableId];
            if (!tables.ContainsKey(order.tableId))
            {
                return;
            }

            Bounds foodBounds = GetRendererBounds(slot.foodObj);
            Collider[] overlaps = Physics.OverlapBox(
                foodBounds.center,
                foodBounds.extents + Vector3.one * 0.08f,
                Quaternion.identity,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide
            );

            GameObject targetTable = tables[order.tableId];
            foreach (Collider overlap in overlaps)
            {
                if (overlap == null || overlap.transform.IsChildOf(slot.foodObj.transform))
                {
                    continue;
                }

                if (overlap.transform == targetTable.transform ||
                    overlap.transform.IsChildOf(targetTable.transform))
                {
                    ServeHeldFood(slot, order.tableId);
                    return;
                }
            }
        }

        /// <summary>
        /// 완성된 요리 하나를 집습니다. 어느 손으로 집었는지는 handOrigin으로 판단하고,
        /// 지정할 수 없으면 비어 있는 손 중 하나(오른손 우선)를 사용합니다.
        /// 양손이 모두 차 있으면 아무 일도 일어나지 않습니다.
        /// </summary>
        public void PickupTableOrder(int tableId, FoodOrderUnit unit, Transform handOrigin = null)
        {
            if (unit == null || !unit.isReady || unit.isServed || unit.foodObject == null)
            {
                return;
            }

            if (!tableOrders.ContainsKey(tableId))
            {
                return;
            }

            HeldFoodSlot slot = ResolveFreeHandSlot(handOrigin);
            if (slot == null)
            {
                // 양손이 이미 요리를 들고 있어 더 집을 수 없습니다.
                return;
            }

            GameObject food = unit.foodObject;
            unit.readyKitchenSlotIndex = -1;

            slot.orderTableId = tableId;
            slot.unit = unit;
            slot.foodObj = food;
            slot.isHolding = true;
            slot.isServed = false;

            Rigidbody[] foodBodies =
                food.GetComponentsInChildren<Rigidbody>(true);

            foreach (Rigidbody foodBody in foodBodies)
            {
                foodBody.useGravity = false;
                foodBody.isKinematic = true;
                foodBody.linearVelocity = Vector3.zero;
                foodBody.angularVelocity = Vector3.zero;
            }

            Transform holdAnchor = FindFoodHoldAnchor(slot == leftHandFood);
            if (holdAnchor != null)
            {
                food.transform.SetParent(holdAnchor, false);
                food.transform.localPosition = Vector3.zero;
                food.transform.localRotation = Quaternion.identity;
            }

            // 집어서 접시가 비는 순간 다음 완성 주문을 해당 접시에 채웁니다.
            FillNextWaitingReadyFood();

            ShowSubtitle($"{unit.menuName}: Table_{tableId} 주문입니다.");
        }

        /// <summary>
        /// handOrigin이 어느 손인지 알 수 있으면 그 손을, 알 수 없거나 이미 차 있으면
        /// 비어 있는 다른 손을 반환합니다. 양손이 모두 차 있으면 null을 반환합니다.
        /// </summary>
        private HeldFoodSlot ResolveFreeHandSlot(Transform handOrigin)
        {
            bool? preferLeft = null;
            if (handOrigin != null)
            {
                string handName = handOrigin.name;
                if (handName.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    preferLeft = true;
                }
                else if (handName.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    preferLeft = false;
                }
            }

            if (preferLeft == true && !leftHandFood.isHolding) return leftHandFood;
            if (preferLeft == false && !rightHandFood.isHolding) return rightHandFood;

            if (!rightHandFood.isHolding) return rightHandFood;
            if (!leftHandFood.isHolding) return leftHandFood;
            return null;
        }

        /// <summary>XR 인터랙터의 상위 트랜스폼 중 "Left"/"Right"가 이름에 포함된 컨트롤러 루트를 찾습니다.</summary>
        private static Transform FindHandRoot(Transform start)
        {
            Transform current = start;
            while (current != null)
            {
                if (current.name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    current.name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return current;
                }
                current = current.parent;
            }
            return start;
        }

        private Transform FindFoodHoldAnchor(bool isLeftHand)
        {
            string controllerName = isLeftHand ? "Left Controller" : "Right Controller";
            string anchorName = isLeftHand ? "Food Hold Anchor Left" : "Food Hold Anchor";

            GameObject controllerObject = GameObject.Find(controllerName);
            Transform hand = controllerObject != null
                ? controllerObject.transform
                : Camera.main != null
                    ? Camera.main.transform
                    : transform;

            Transform existing = hand.Find(anchorName);
            if (existing != null)
            {
                return existing;
            }

            GameObject anchorObject = new GameObject(anchorName);
            Transform anchor = anchorObject.transform;
            anchor.SetParent(hand, false);
            anchor.localPosition = new Vector3(0f, 0.02f, 0.12f);
            anchor.localRotation = Quaternion.Euler(15f, 0f, 0f);
            return anchor;
        }

        /// <summary>한쪽 손이 들고 있는 요리 하나를 지정한 테이블의 손님 자리에 내려놓습니다.</summary>
        private void ServeHeldFood(HeldFoodSlot slot, int tableId)
        {
            if (slot == null || !slot.isHolding || slot.orderTableId < 0 ||
                !tableOrders.ContainsKey(slot.orderTableId))
            {
                return;
            }

            TableOrderData order = tableOrders[slot.orderTableId];
            FoodOrderUnit unit = slot.unit;

            if (order == null || unit == null || unit.isServed || order.incidentFailed)
            {
                return;
            }

            if (tableId != order.tableId)
            {
                ShowSubtitle(
                    $"잘못된 테이블입니다. {unit.menuName}은 Table_{order.tableId} 주문입니다."
                );
                return;
            }

            if (!restaurantTables.TryGetValue(tableId,
                    out RestaurantTable targetTable))
            {
                ShowSubtitle($"Table_{tableId} 배치 정보를 찾지 못했습니다.");
                return;
            }

            Transform point = targetTable.GetFoodPoint(unit.guestSeatIndex);
            if (point == null)
            {
                ShowSubtitle(
                    $"Table_{tableId} Seat_{unit.guestSeatIndex}의 FoodPoint가 없습니다.");
                return;
            }

            GameObject servedPrefab = GetFoodPrefab(unit.menuName);
            GameObject servedFood = servedPrefab != null
                ? Instantiate(servedPrefab, point.position, point.rotation)
                : CreateMenuVisual(unit.menuName);

            if (servedPrefab == null)
            {
                servedFood.transform.SetPositionAndRotation(
                    point.position, point.rotation);
            }

            servedFood.name =
                $"ServedFood_Table_{tableId}_Seat_{unit.guestSeatIndex}_{unit.menuName}";
            unit.servedFoodObject = servedFood;

            GameObject transportFood = slot.foodObj;
            unit.foodObject = null;
            slot.foodObj = null;
            slot.isHolding = false;
            slot.isServed = true;
            slot.orderTableId = -1;
            slot.unit = null;
            if (transportFood != null)
            {
                transportFood.transform.SetParent(null, true);
                Destroy(transportFood);
            }

            unit.isServed = true;
            // 제한시간이 끝나기 전에 해당 테이블에 요리가 실제로 놓였을 때 돌발상황 성공을 판정했음.
            NotifyFoodServedForComplaint(order.tableId);

            // 주문의 요리가 모두 서빙되었을 때만 식사를 시작합니다.
            // 손님이 여러 명이면 양손으로 나눠 여러 번 왕복해야 모두 서빙됩니다.
            if (order.isServed)
            {
                StartCoroutine(EatTableOrder(order));
            }
        }

        private IEnumerator EatTableOrder(TableOrderData order)
        {
            order.isEating = true;
            HideSubtitle();

            List<TestGuest> tableGuests = activeGuests.FindAll(
                guest => guest != null && guest.currentTableId == order.tableId
            );

            foreach (TestGuest guest in tableGuests)
            {
                guest.SetState(GuestState.Eating);
                guest.PlayEatingAnimation();
            }

            if (tableGuests.Count > 0)
            {
                CreateGuestSubtitleUI(tableGuests[0].transform);
                ShowGuestSubtitle($"손님: {order.BuildSummary()} 잘 먹겠습니다!");
            }

            yield return new WaitForSeconds(tableEatingDuration);
            HideGuestSubtitle();

            if (order.incidentSucceeded && tableGuests.Count > 0)
            {
                CreateGuestSubtitleUI(tableGuests[0].transform);
                ShowGuestSubtitle("손님: 돌발상황을 해결해 주셔서 감사합니다!");
                yield return StartCoroutine(WaitDialogueAdvance(true));
                HideGuestSubtitle();
            }

            // 테이블당 한 번, 3가지 작별 인사 중 하나를 무작위로 보여줍니다.
            if (tableGuests.Count > 0)
            {
                CreateGuestSubtitleUI(tableGuests[0].transform);
                string farewell =
                    GuestFarewellLines[UnityEngine.Random.Range(0, GuestFarewellLines.Length)];
                ShowGuestSubtitle($"손님: {farewell}");
                yield return new WaitForSeconds(GuestFarewellLineDuration);
                HideGuestSubtitle();
            }

            // 손님이 일어나 나가기 시작하는 시점에 대화창과 테이블 주문 패널을 바로 정리합니다.
            // 퇴장 애니메이션이 끝날 때까지 기다리지 않습니다.
            ClearTableOrderVisuals(order.tableId);

            int leavingGuests = 0;
            Vector3 exitPosition = guestSpawnPoint != null
                ? guestSpawnPoint.position
                : transform.position;

            foreach (TestGuest guest in tableGuests)
            {
                if (guest != null)
                {
                    guest.SetState(GuestState.Leaving);
                    activeGuests.Remove(guest);
                    leavingGuests++;
                    TestGuest leavingGuest = guest;
                    leavingGuest.LeaveRestaurant(
                        exitPosition,
                        () =>
                        {
                            if (leavingGuest != null)
                            {
                                Destroy(leavingGuest.gameObject);
                            }
                            leavingGuests--;
                        }
                    );
                }
            }

            while (leavingGuests > 0)
            {
                yield return null;
            }

            if (restaurantTables.ContainsKey(order.tableId))
            {
                restaurantTables[order.tableId].Release();
            }

            tableOccupancies[order.tableId] = 0;
            order.isEating = false;
            order.isFinished = true;
            // 손님이 완전히 자리를 뜬 뒤에 남은 접시를 치웁니다.
            DestroyOrderFoodObjects(order);
        }

        /// <summary>
        /// 손님이 일어나 나가기 시작하는 시점에 테이블의 음식, 대화창, 주문 진행 패널과
        /// 주문 데이터를 모두 즉시 정리합니다. 퇴장 애니메이션이 끝나기를 기다리지 않습니다.
        /// 주문 데이터가 남아서 다음 프레임에 패널이 다시 생기는 문제도 막았음.
        /// </summary>
        private void ClearTableOrderVisuals(int tableId)
        {
            TableOrderData order;
            tableOrders.TryGetValue(tableId, out order);
            if (order != null)
            {
                RecordOrderResult(order, !order.incidentFailed);
            }

            GameObject panel;
            if (tableOrderPanelObjects.TryGetValue(tableId, out panel) && panel != null)
            {
                Destroy(panel);
            }

            tableOrderPanelObjects.Remove(tableId);
            tableOrderPanelTexts.Remove(tableId);
            tableOrderPanelFills.Remove(tableId);
            tableOrders.Remove(tableId);

            if (rightHandFood.orderTableId == tableId)
            {
                rightHandFood.orderTableId = -1;
                rightHandFood.unit = null;
                rightHandFood.foodObj = null;
                rightHandFood.isHolding = false;
            }

            if (leftHandFood.orderTableId == tableId)
            {
                leftHandFood.orderTableId = -1;
                leftHandFood.unit = null;
                leftHandFood.foodObj = null;
                leftHandFood.isHolding = false;
            }

            // 대화창도 함께 지워서 손님이 일어난 뒤에 말풍선이 남아있지 않게 합니다.
            HideGuestSubtitle();
            UpdateSimulationDashboard();
        }

        /// <summary>
        /// 주문에 남아있는 요리 오브젝트(들고 있거나 테이블에 놓인 음식)를 정리합니다.
        /// 손님이 실제로 자리를 떠난 뒤(퇴장 애니메이션 종료 시점)에 호출합니다.
        /// </summary>
        private void DestroyOrderFoodObjects(TableOrderData order)
        {
            if (order == null) return;

            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null) continue;
                if (unit.foodObject != null)
                {
                    Destroy(unit.foodObject);
                    unit.foodObject = null;
                }
                if (unit.servedFoodObject != null)
                {
                    Destroy(unit.servedFoodObject);
                    unit.servedFoodObject = null;
                }
            }
        }
    }
}
