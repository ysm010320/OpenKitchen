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
        private readonly Queue<TableOrderData> waitingReadyFoodOrders =
            new Queue<TableOrderData>();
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

        private IEnumerator CookSingleTableOrder(TableOrderData order)
        {
            if (order == null || order.isCooking || order.isReady)
            {
                yield break;
            }

            order.cookElapsed = 0f;
            order.cookingStartedAt = Time.time;
            order.isCooking = true;
            order.isReady = false;

            Debug.Log(
                $"[Cooking] Table_{order.tableId} {order.menuName} " +
                $"조리 시작 ({order.cookDuration:0.#}초)"
            );

            while (order.cookElapsed < order.cookDuration)
            {
                order.cookElapsed += Time.deltaTime;
                yield return null;
            }

            order.cookElapsed = order.cookDuration;
            order.isCooking = false;
            order.isReady = true;
            CreateReadyFoodForOrder(order);

            Debug.Log(
                $"[Cooking] Table_{order.tableId} {order.menuName} 완료"
            );
        }

        private void CreateReadyFoodForOrder(TableOrderData order)
        {
            int dishCount = order != null && order.menuNames != null && order.menuNames.Count > 0
                ? order.menuNames.Count : 1;
            if (order == null || order.foodObjects.Count >= dishCount)
            {
                return;
            }

            GameObject food;
            int dishIndex = order.foodObjects.Count;
            string menu = order.menuNames != null && dishIndex < order.menuNames.Count
                ? order.menuNames[dishIndex]
                : order.menuName ?? "메뉴";

            GameObject mappedPrefab = GetFoodPrefab(menu);

            if (mappedPrefab != null)
            {
                food = Instantiate(mappedPrefab);
            }
            else
            {
                food = CreateMenuVisual(menu);
            }

            food.name = $"ReadyFood_Table_{order.tableId}_{menu}";

            Transform basis = foodSpawnPoint != null
                ? foodSpawnPoint
                : transform;

            int column = readyFoodSlotIndex % 4;
            int row = readyFoodSlotIndex / 4;
            Vector3 basePosition = foodSpawnPoint != null
                ? foodSpawnPoint.position
                : transform.position + Vector3.up;

            food.transform.position =
                basePosition +
                basis.right * ((column - 1.5f) * 0.8f) +
                basis.forward * (row * 0.8f);
            readyFoodSlotIndex++;

            Bounds foodBounds = GetRendererBounds(food);
            float counterTop = GetKitchenCounterTop();
            food.transform.position += Vector3.up *
                (counterTop + foodSpawnHeightOffset - foodBounds.min.y);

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
            item.dishObject = food;
            item.menuName = menu;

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
                colliderItem.dishObject = food;
                colliderItem.menuName = menu;
            }

            CreateFoodPickupButton(food.transform, menu, order.tableId);

            XRSimpleInteractable interactable =
                food.GetComponent<XRSimpleInteractable>();
            if (interactable == null)
            {
                interactable = food.AddComponent<XRSimpleInteractable>();
            }
            int pickupTableId = order.tableId;
            interactable.selectEntered.AddListener(args =>
                PickupTableOrder(pickupTableId, food,
                    args.interactorObject != null ? args.interactorObject.transform : null));

            order.foodObjects.Add(food);
            if (order.foodObject == null) order.foodObject = food;
            if (order.foodObjects.Count < dishCount)
            {
                CreateReadyFoodForOrder(order);
            }
        }

        private int GetFreeKitchenReadyPlateSlot()
        {
            EnsureKitchenReadyPlateSlots();
            for (int slot = 0; slot < kitchenReadyPlateSlots.Count; slot++)
            {
                bool occupied = false;
                foreach (TableOrderData order in tableOrders.Values)
                {
                    if (order != null && order.foodObject != null &&
                        order.readyKitchenSlotIndex == slot)
                    {
                        occupied = true;
                        break;
                    }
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
            while (waitingReadyFoodOrders.Count > 0)
            {
                if (GetFreeKitchenReadyPlateSlot() < 0) return;
                TableOrderData nextOrder = waitingReadyFoodOrders.Dequeue();
                if (nextOrder == null || nextOrder.isServed ||
                    nextOrder.incidentFailed || nextOrder.foodObject != null ||
                    !tableOrders.ContainsKey(nextOrder.tableId))
                    continue;
                CreateReadyFoodForOrder(nextOrder);
                return;
            }
        }

        private void UpdateReadyFoodPickupInput()
        {
            if ((leftHeldFoodObj != null && rightHeldFoodObj != null) || Camera.main == null)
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

                PickupTableOrder(item.tableId,
                    item.dishObject != null ? item.dishObject : item.gameObject, null);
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
                    (heldFoodObj != null && renderer.transform.IsChildOf(heldFoodObj.transform)))
                {
                    continue;
                }

                top = found ? Mathf.Max(top, renderer.bounds.max.y) : renderer.bounds.max.y;
                found = true;
            }

            return top;
        }

        private GameObject GetFoodPrefab(string menu)
        {
            if (string.IsNullOrWhiteSpace(menu)) return null;

            if (menu.Contains("버거"))
            {
                return burgerFoodPrefab;
            }

            if (menu.Contains("소고기") || menu.Contains("비프"))
            {
                return beefDishFoodPrefab;
            }

            if (menu.Contains("치킨"))
            {
                return chickenDishFoodPrefab != null
                    ? chickenDishFoodPrefab
                    : chickenPrefab;
            }

            if (menu.Contains("생선") || menu.Contains("대구"))
            {
                return fishDishFoodPrefab;
            }

            if (menu.Contains("문어"))
            {
                return octopusDishFoodPrefab;
            }

            if (menu.Contains("피자")) return pizzaFoodPrefab;
            if (menu.Contains("파스타")) return pastaFoodPrefab;
            if (menu.Contains("샐러드")) return saladFoodPrefab;
            if (menu.Contains("스테이크"))
            {
                return steakFoodPrefab != null
                    ? steakFoodPrefab
                    : beefDishFoodPrefab;
            }
            if (menu.Contains("떡볶이")) return tteokbokkiFoodPrefab;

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
            int tableId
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
            button.onClick.AddListener(() => PickupTableOrder(tableId));

            BoxCollider collider = canvasObject.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(260f, 110f, 18f);

            ReadyFoodItem pickup = canvasObject.AddComponent<ReadyFoodItem>();
            pickup.runner = this;
            pickup.tableId = tableId;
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
                    $"Table_{order.tableId}\n{order.menuName}\n{state}  {Mathf.RoundToInt(progress * 100f)}%";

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
                    body.AppendLine($"Table_{tableId}  {order.menuName}  |  {state}");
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
            if (heldTableOrderId < 0 || heldFoodObj == null ||
                !tableOrders.ContainsKey(heldTableOrderId))
            {
                return;
            }

            TableOrderData order = tableOrders[heldTableOrderId];
            if (!tables.ContainsKey(order.tableId))
            {
                return;
            }

            Bounds foodBounds = GetRendererBounds(heldFoodObj);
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
                if (overlap == null || overlap.transform.IsChildOf(heldFoodObj.transform))
                {
                    continue;
                }

                if (overlap.transform == targetTable.transform ||
                    overlap.transform.IsChildOf(targetTable.transform))
                {
                    ServeTableOrder(order.tableId);
                    return;
                }
            }
        }

        public void PickupTableOrder(int tableId)
        {
            if (!tableOrders.ContainsKey(tableId))
            {
                return;
            }

            TableOrderData order = tableOrders[tableId];
            GameObject dish = order.foodObjects.Find(candidate =>
                candidate != null && candidate != leftHeldFoodObj && candidate != rightHeldFoodObj);
            PickupTableOrder(tableId, dish, null);
        }

        public void PickupTableOrder(int tableId, GameObject dish, Transform interactor)
        {
            if (!tableOrders.ContainsKey(tableId) || dish == null)
            {
                return;
            }

            TableOrderData order = tableOrders[tableId];
            if (!order.isReady || order.isServed || !order.foodObjects.Contains(dish)) return;

            bool wantsLeft = IsLeftHandTransform(interactor);
            bool useLeft = wantsLeft ? leftHeldFoodObj == null :
                rightHeldFoodObj != null && leftHeldFoodObj == null;
            if (useLeft && leftHeldFoodObj != null || !useLeft && rightHeldFoodObj != null) return;

            heldTableOrderId = tableId;
            heldFoodObj = dish;
            if (useLeft)
            {
                leftHeldFoodObj = dish;
                leftHeldTableOrderId = tableId;
            }
            else
            {
                rightHeldFoodObj = dish;
                rightHeldTableOrderId = tableId;
            }
            isHoldingFood = true;
            isFoodServed = false;

            Rigidbody[] foodBodies =
                dish.GetComponentsInChildren<Rigidbody>(true);

            foreach (Rigidbody foodBody in foodBodies)
            {
                foodBody.useGravity = false;
                foodBody.isKinematic = true;
                foodBody.linearVelocity = Vector3.zero;
                foodBody.angularVelocity = Vector3.zero;
            }

            Transform holdAnchor = FindFoodHoldAnchor(useLeft);
            if (holdAnchor != null)
            {
                dish.transform.SetParent(holdAnchor, false);
                dish.transform.localPosition = Vector3.zero;
                dish.transform.localRotation = Quaternion.identity;
            }

            ReadyFoodItem dishItem = dish.GetComponentInChildren<ReadyFoodItem>(true);
            string dishMenu = dishItem != null && !string.IsNullOrEmpty(dishItem.menuName)
                ? dishItem.menuName : order.menuName;
            ShowSubtitle($"{dishMenu}: Table_{tableId} 주문입니다. (양손에 최대 2개 운반 가능)");
        }

        private Transform FindFoodHoldAnchor(bool leftHand)
        {
            GameObject controller = GameObject.Find(leftHand ? "Left Controller" : "Right Controller");
            if (controller == null)
            {
                string handToken = leftHand ? "left" : "right";
                foreach (ActionBasedController candidate in
                    FindObjectsByType<ActionBasedController>(
                        FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (candidate.name.ToLowerInvariant().Contains(handToken))
                    {
                        controller = candidate.gameObject;
                        break;
                    }
                }
            }
            Transform hand = controller != null
                ? controller.transform
                : Camera.main != null
                    ? Camera.main.transform
                    : transform;

            string anchorName = leftHand ? "Left Food Hold Anchor" : "Right Food Hold Anchor";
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

        private static bool IsLeftHandTransform(Transform candidate)
        {
            while (candidate != null)
            {
                string lowerName = candidate.name.ToLowerInvariant();
                if (lowerName.Contains("left")) return true;
                if (lowerName.Contains("right")) return false;
                candidate = candidate.parent;
            }
            return false;
        }

        private void ServeTableOrder(int tableId)
        {
            if (
                heldTableOrderId < 0 ||
                !tableOrders.ContainsKey(heldTableOrderId)
            )
            {
                return;
            }

            TableOrderData order = tableOrders[heldTableOrderId];

            if (order.isServed)
            {
                return;
            }

            if (tableId != order.tableId)
            {
                ShowSubtitle(
                    $"잘못된 테이블입니다. {order.menuName}은 Table_{order.tableId} 주문입니다."
                );
                return;
            }

            if (!restaurantTables.TryGetValue(tableId,
                    out RestaurantTable targetTable))
            {
                ShowSubtitle($"Table_{tableId} 배치 정보를 찾지 못했습니다.");
                return;
            }

            List<TestGuest> tableGuests = activeGuests.FindAll(
                guest => guest != null && guest.currentTableId == tableId);
            tableGuests.Sort((left, right) =>
                left.seatIndex.CompareTo(right.seatIndex));

            if (tableGuests.Count == 0)
            {
                ShowSubtitle($"Table_{tableId}에 착석한 손님이 없습니다.");
                return;
            }

            if (order.servedFoodObjects == null)
            {
                order.servedFoodObjects = new List<GameObject>();
            }

            List<GameObject> carriedDishes = new List<GameObject>();
            if (leftHeldTableOrderId == tableId && leftHeldFoodObj != null)
                carriedDishes.Add(leftHeldFoodObj);
            if (rightHeldTableOrderId == tableId && rightHeldFoodObj != null)
                carriedDishes.Add(rightHeldFoodObj);

            if (carriedDishes.Count == 0) return;

            foreach (GameObject transportFood in carriedDishes)
            {
                if (order.servedDishCount >= tableGuests.Count) break;

                ReadyFoodItem dishItem =
                    transportFood.GetComponentInChildren<ReadyFoodItem>(true);
                string dishMenu = dishItem != null && !string.IsNullOrEmpty(dishItem.menuName)
                    ? dishItem.menuName : order.menuName;
                TestGuest guest = tableGuests[order.servedDishCount];
                Transform point = targetTable.GetFoodPoint(guest.seatIndex);
                if (point == null)
                {
                    ShowSubtitle($"Table_{tableId} Seat_{guest.seatIndex}의 FoodPoint가 없습니다.");
                    return;
                }

                GameObject servedPrefab = GetFoodPrefab(dishMenu);
                GameObject servedFood = servedPrefab != null
                    ? Instantiate(servedPrefab, point.position, point.rotation)
                    : CreateMenuVisual(dishMenu);

                if (servedPrefab == null)
                {
                    servedFood.transform.SetPositionAndRotation(
                        point.position, point.rotation);
                }

                servedFood.name =
                    $"ServedFood_Table_{tableId}_Seat_{guest.seatIndex}_{dishMenu}";
                order.servedFoodObjects.Add(servedFood);
                order.servedDishCount++;

                transportFood.transform.SetParent(null, true);
                order.foodObjects.Remove(transportFood);
                Destroy(transportFood);

                if (transportFood == leftHeldFoodObj)
                {
                    leftHeldFoodObj = null;
                    leftHeldTableOrderId = -1;
                }
                if (transportFood == rightHeldFoodObj)
                {
                    rightHeldFoodObj = null;
                    rightHeldTableOrderId = -1;
                }
            }

            order.foodObject = order.foodObjects.Find(candidate => candidate != null);
            heldFoodObj = rightHeldFoodObj != null ? rightHeldFoodObj : leftHeldFoodObj;
            heldTableOrderId = rightHeldTableOrderId >= 0
                ? rightHeldTableOrderId : leftHeldTableOrderId;
            isHoldingFood = heldFoodObj != null;
            isFoodServed = !isHoldingFood;

            int requiredDishCount = order.menuNames != null && order.menuNames.Count > 0
                ? order.menuNames.Count : tableGuests.Count;
            if (order.servedDishCount < requiredDishCount)
            {
                ShowSubtitle(
                    $"Table_{tableId}: {order.servedDishCount}/{requiredDishCount}개 서빙 완료. " +
                    $"남은 음식 {requiredDishCount - order.servedDishCount}개를 가져오세요.");
                return;
            }

            order.isServed = true;
            // 제한시간이 끝나기 전에 해당 테이블에 음식이 실제로 놓였을 때 돌발상황 성공을 판정했음.
            NotifyFoodServedForComplaint(order.tableId);
            StartCoroutine(EatTableOrder(order));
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
                ShowGuestSubtitle($"손님: {order.menuName} 잘 먹겠습니다!");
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
            ClearTableOrderAfterGuestsLeave(order.tableId);
        }

        /// <summary>
        /// 손님이 퇴장한 테이블의 음식, 주문 말풍선, 진행 패널과 주문 데이터를 모두 정리했음.
        /// 주문 데이터가 남아서 다음 프레임에 패널이 다시 생기는 문제도 막았음.
        /// </summary>
        private void ClearTableOrderAfterGuestsLeave(int tableId)
        {
            TableOrderData order;
            if (tableOrders.TryGetValue(tableId, out order) && order != null && order.foodObject != null)
            {
                Destroy(order.foodObject);
                order.foodObject = null;
            }

            if (order != null && order.servedFoodObjects != null)
            {
                foreach (GameObject servedFood in order.servedFoodObjects)
                {
                    if (servedFood != null) Destroy(servedFood);
                }
                order.servedFoodObjects.Clear();
            }

            if (order != null && order.foodObjects != null)
            {
                foreach (GameObject pendingFood in order.foodObjects)
                {
                    if (pendingFood != null) Destroy(pendingFood);
                }
                order.foodObjects.Clear();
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

            if (heldTableOrderId == tableId)
            {
                heldTableOrderId = -1;
                heldFoodObj = null;
                isHoldingFood = false;
            }
            if (leftHeldTableOrderId == tableId)
            {
                leftHeldTableOrderId = -1;
                leftHeldFoodObj = null;
            }
            if (rightHeldTableOrderId == tableId)
            {
                rightHeldTableOrderId = -1;
                rightHeldFoodObj = null;
            }

            UpdateSimulationDashboard();
        }
    }
}
