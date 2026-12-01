using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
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
            "다음에 또 올게요!"
        };
        private const float GuestFarewellLineDuration = 1.6f;
        private static readonly string[] DelayDialogueLines =
        {
            "오래 걸리네..",
            "늦게 나오나 봐..",
            "아, 언제 나와.."
        };
        // 지연 대사는 테이블당 최대 이 인원까지만 말합니다.
        private const int DelayDialogueMaxSpeakers = 2;
        // 두 번째 손님은 첫 손님 말이 끝날 즈음 이어서 말합니다.
        private const float DelayDialogueStagger = 1.2f;
        private static readonly string[] ScoldLines =
        {
            "아니, 왜 이렇게 늦게 나와요?",
            "바쁜데 제 시간 책임져 주실 거예요?"
        };
        private const float ScoldLineDuration = 2.4f;
        // 직원이 테이블로 오기를 기다리는 최대 시간(초). 넘으면 그 자리에서 혼냅니다.
        private const float ScoldCallWaitSeconds = 8f;
        private const float ScoldApproachDistance = 2.2f;
        private const float DelayDialogueDuration = 2f;
        private const float DelayGraceSeconds = 10f;
        // 일반(돌발상황 미선정) 손님의 퇴장 기준 = 위자드에서 설정한 돌발상황 제한시간 + 이 값.
        private const float GeneralExitExtraSeconds = 30f;
        private const float DefaultComplaintTimeLimit = 30f;
        private static readonly Vector3[] KitchenReadyPlateLocalPositions =
        {
            new Vector3(3.201f, -0.277f, 1.711f),
            new Vector3(3.201f, -0.277f, 2.178f),
            new Vector3(3.201f, -0.277f, 2.690f),
            new Vector3(3.201f, -0.277f, 3.139f),
            new Vector3(3.201f, -0.277f, 3.616f)
        };
        private readonly List<Transform> kitchenReadyPlateSlots =
            new List<Transform>();
        private readonly Queue<(TableOrderData order, FoodOrderUnit unit)>
            waitingReadyFoodUnits =
                new Queue<(TableOrderData order, FoodOrderUnit unit)>();
        private readonly Dictionary<int, GameObject> tableOrderPanelObjects =
            new Dictionary<int, GameObject>();
        // 상태 창(운영 현황·매출·키오스크 주문) 새 디자인(2026-11-19). 몸을 따라가는 창 3개
        private StatusWindows statusWindows;
        private readonly List<StatusWindows.TableRow> statusTableRows = new List<StatusWindows.TableRow>();
        private float liveRevenueTotal;
        private int liveOrderedDishCount;

        /// <summary>주문에 포함된 요리마다 각각의 조리 코루틴을 시작합니다.</summary>
        private void StartCookingOrder(TableOrderData order)
        {
            if (order == null)
            {
                return;
            }

            // 직접 조리 모드는 자동 조리 대신 주문 내역 UI에서 "음식 내보내기"를 눌러야 완성됩니다.
            if (IsManualCooking)
            {
                BeginManualCooking(order);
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
                // SM_XXXDish_URP류 프리팹은 접시가 포함되어 있지 않은 요리 메시라서,
                // 접시 위에 얹은 것처럼 보이도록 접시와 같은 위치에 함께 묶습니다.
                food = new GameObject(menu);

                // 카탈로그 메뉴의 프리팹에 그릇/접시가 이미 들어 있으면 기본 접시를 따로 붙이지 않습니다.
                bool plateAlreadyIncluded =
                    FoodMenuRegistry.TryGetEntry(menu, out FoodMenuCatalog.Entry plateEntry) &&
                    plateEntry.includesPlate;

                if (readyPlatePrefab != null && !plateAlreadyIncluded)
                {
                    GameObject plateVisual = Instantiate(readyPlatePrefab, food.transform);
                    plateVisual.name = "PlateVisual";
                    plateVisual.transform.localPosition = Vector3.zero;
                    plateVisual.transform.localRotation = Quaternion.identity;
                }

                GameObject dish = Instantiate(mappedPrefab, food.transform);
                dish.transform.localPosition = Vector3.zero;
                dish.transform.localRotation = Quaternion.identity;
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
                    args.interactorObject.transform));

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

            Ray ray;

            // VR 컨트롤러 검지 트리거가 눌렸으면 컨트롤러가 가리키는
            // 방향으로, 아니면 마우스 클릭 시 화면 중앙 방향으로
            // 레이캐스트합니다. 기존에는 마우스 클릭만 확인해서
            // VR에서는 음식을 절대 집을 수 없었습니다.
            if (!XRControllerInputBootstrap.TryGetTriggerRayThisFrame(out ray))
            {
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

                // 마우스 커서가 가리키는 곳으로 쏩니다(커서가 잠겨 있으면 화면 가운데).
                ray = GetMouseScreenRay();
            }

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

            // 메뉴 카탈로그(Resources/FoodMenuCatalog)에 등록된 메뉴는 그 프리팹을 우선 씁니다.
            if (FoodMenuRegistry.TryGetEntry(menu, out FoodMenuCatalog.Entry catalogEntry) &&
                catalogEntry.prefab != null)
            {
                return catalogEntry.prefab;
            }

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
            // 1인칭 HUD 창과 같은 카드(2026-11-23): 테이블 번호 배지 + 메뉴 + 파란 "집기" 버튼.
            // 예전 주황 카드(0.9m)는 옆 접시(약 0.47m 간격) 버튼과 겹쳐서 0.4m 폭으로 줄였습니다.
            const float Width = 200f;
            const float Height = 130f;
            const float Pad = 12f;
            HudWindow window = HudWindow.Create("FoodPickupButton", new Vector2(Width, Height));
            window.SetMoveBarVisible(false);
            window.Canvas.sortingOrder = 160;

            GameObject canvasObject = window.gameObject;
            canvasObject.transform.SetParent(parent, false);
            canvasObject.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            canvasObject.transform.localScale = Vector3.one * 0.002f;
            canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform content = window.Content;
            Image surface = content.GetComponent<Image>();

            Image badge = window.AddImage(content, new Rect(Pad, Pad, 64f, 28f), HudTheme.Role.InfoFill, 8);
            window.AddText(badge.rectTransform, new Rect(0f, 0f, 64f, 28f), $"{tableId}번", 16f,
                HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);

            TextMeshProUGUI menuText = window.AddText(content, new Rect(Pad, 44f, Width - Pad * 2f, 32f), menu, 20f,
                HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft, true);
            menuText.enableAutoSizing = true;
            menuText.fontSizeMin = 12f;
            menuText.fontSizeMax = 20f;
            menuText.textWrappingMode = TextWrappingModes.NoWrap;
            menuText.overflowMode = TextOverflowModes.Ellipsis;

            Image pickStrip = window.AddImage(content, new Rect(Pad, 84f, Width - Pad * 2f, 34f),
                HudTheme.Role.AccentFill, 12);
            window.AddText(pickStrip.rectTransform, new Rect(0f, 0f, Width - Pad * 2f, 34f), "집기", 18f,
                HudTheme.Role.OnAccent, TextAlignmentOptions.Center, true);

            // 카드 어디를 눌러도 집기
            Button button = canvasObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => PickupTableOrder(tableId, unit));
            button.onClick.AddListener(AudioManager.Instance.PlayButtonClick);

            BoxCollider collider = canvasObject.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(Width, Height + 28f, 18f);

            ReadyFoodItem pickup = canvasObject.AddComponent<ReadyFoodItem>();
            pickup.runner = this;
            pickup.tableId = tableId;
            pickup.unit = unit;
            canvasObject.AddComponent<FoodPickupButtonBillboard>();

            // 예전처럼 기본 레이어(주방 패스스루 전환 코드가 필요하면 UI 레이어로 옮김), 주방 물건에 가려지지 않게.
            WorldUiOverlay.SetLayerRecursive(canvasObject.transform, 0);
            WorldUiOverlay.Apply(canvasObject);

            // 레이와 손가락 누르기 모두 Meta Interaction SDK 가 맡습니다(2026-11-23). 예전에는 손가락을
            // ReadyFoodItem(충돌체)으로만 받아서 핸드트래킹으로 눌리지 않았습니다.
            // 두 번 눌려도 같은 음식을 두 손에 집지 않게 PickupTableOrder 에서 막습니다.
            IsdkCanvasInput.Attach(window.Canvas, 30f, enablePoke: true);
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

                // 이 테이블 손님이 대사를 말하는 동안에는 패널을 숨겼다가, 대사가 끝나면 보여 줍니다(2026-11-23).
                GameObject panelObject = tableOrderPanelObjects[order.tableId];
                bool showPanel = order.tableId != CurrentSpeakingTableId;
                if (panelObject.activeSelf != showPanel) panelObject.SetActive(showPanel);

                // 상태: 0 조리 대기, 1 조리 중, 2 서빙 대기, 3 식사 중, 4 완료
                float progress = Mathf.Clamp01(order.Progress);
                int state = 0;

                if (order.isCooking)
                {
                    state = 1;
                }
                else if (order.isReady)
                {
                    progress = 1f;
                    state = order.isServed ? 3 : 2;
                }

                if (order.isFinished)
                {
                    progress = 1f;
                    state = 4;
                }

                // 메뉴 조리시간보다 10초 지나면 그라데이션으로 점점 빨갛게,
                // 거기서 (위자드에 설정된 돌발상황 제한시간 + 30초)를 더 넘기면 일반 손님도 퇴장합니다.
                // 돌발상황이 뜬 테이블은 그라데이션 없이 바로 새빨갛게 표시합니다.
                float elapsedCookTime = order.cookingStartedAt >= 0f
                    ? Time.time - order.cookingStartedAt
                    : 0f;
                float delayStart = order.cookDuration + DelayGraceSeconds;
                float generalLeaveWindow = GetConfiguredComplaintTimeLimit(order) + GeneralExitExtraSeconds;
                float delayEnd = delayStart + generalLeaveWindow;
                bool isDelayed = !order.isServed && elapsedCookTime > delayStart;
                float delayRatio = order.incidentTriggered
                    ? 1f
                    : (order.isServed
                        ? 0f
                        : Mathf.Clamp01((elapsedCookTime - delayStart) / generalLeaveWindow));

                // 바뀐 값만 다시 그립니다(매 프레임 글자를 새로 만들지 않음, 2026-11-23).
                RefreshTableOrderPanel(order, state, progress, delayRatio);

                if (isDelayed && !order.delayDialogueShown)
                {
                    order.delayDialogueShown = true;
                    List<TestGuest> delayedGuests = activeGuests.FindAll(guest =>
                        guest != null && guest.currentTableId == order.tableId);
                    int speakers = Mathf.Min(DelayDialogueMaxSpeakers, delayedGuests.Count);
                    int firstLine = UnityEngine.Random.Range(0, DelayDialogueLines.Length);
                    for (int s = 0; s < speakers; s++)
                    {
                        // 두 사람이 같은 말을 하지 않도록 대사를 하나씩 건너뜁니다.
                        string delayLine = DelayDialogueLines[(firstLine + s) % DelayDialogueLines.Length];
                        StartCoroutine(ShowDelayDialogue(delayedGuests[s], delayLine, s * DelayDialogueStagger));
                    }
                }

                // 돌발상황으로 선택되지 않은 일반 테이블은 자체 30초 유예가 끝나면 퇴장시킵니다.
                // 돌발상황이 이미 뜬 테이블은 그쪽 자체 제한시간 로직에 맡깁니다.
                bool generalTimeoutExceeded = !order.isServed && !order.isFinished &&
                    !order.incidentTriggered && !order.incidentFailed &&
                    elapsedCookTime >= delayEnd;
                if (generalTimeoutExceeded)
                {
                    order.incidentFailed = true;
                    StartCoroutine(HandleGeneralDelayExit(order));
                }
            }
        }

        private IEnumerator ShowDelayDialogue(TestGuest guest, string line, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (guest == null) yield break;

            // 손님마다 따로 말풍선을 띄워 두 명이 동시에 말해도 서로 덮어쓰지 않습니다.
            yield return StartCoroutine(
                ShowHospitalityGuestLine(guest.transform, "손님", line, DelayDialogueDuration));
        }

        /// <summary>
        /// 음식이 너무 늦어 손님이 나가기 전, 직원(플레이어)을 불러 혼내는 장면입니다.
        /// 한 명이 손을 들어 부르고, 직원이 다가오면(또는 잠시 뒤) 테이블 손님이 한 마디씩 하고,
        /// 직원이 "죄송합니다."라고 사과한 뒤 끝납니다. 그다음 호출한 쪽에서 손님을 내보냅니다.
        /// </summary>
        private IEnumerator RunDelayScoldScene(int tableId, List<TestGuest> tableGuests, TestGuest caller)
        {
            List<TestGuest> speakers = tableGuests.FindAll(guest => guest != null);
            if (caller != null && speakers.Remove(caller)) speakers.Insert(0, caller);
            if (speakers.Count == 0) yield break;

            // 1) 손을 들고 직원을 부릅니다.
            GuestHandRaise.Raise(speakers[0], 2f);
            StartCoroutine(ShowHospitalityGuestLine(speakers[0].transform, "손님", "저기요!", 2f));
            ShowHospitalityHint($"{tableId}번 테이블 손님이 부르고 있어요.", 2f);

            // 2) 직원이 테이블로 오기를 기다립니다(너무 오래 걸리면 그 자리에서 진행).
            Vector3 tablePosition = speakers[0].transform.position;
            if (tables.TryGetValue(tableId, out GameObject tableObj) && tableObj != null)
            {
                tablePosition = tableObj.transform.position;
            }
            float waitStart = Time.time;
            yield return new WaitForSeconds(1f);
            while (Time.time - waitStart < ScoldCallWaitSeconds)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 offset = cam.transform.position - tablePosition;
                    offset.y = 0f;
                    if (offset.magnitude <= ScoldApproachDistance) break;
                }
                yield return null;
            }

            // 3) 테이블 손님 최대 2명이 한 마디씩 혼냅니다(혼자면 한 사람이 두 마디).
            for (int i = 0; i < ScoldLines.Length; i++)
            {
                TestGuest speaker = speakers[Mathf.Min(i, speakers.Count - 1)];
                if (speaker == null) continue;
                yield return StartCoroutine(
                    ShowHospitalityGuestLine(speaker.transform, "손님", ScoldLines[i], ScoldLineDuration));
            }

            // 4) 직원이 사과합니다.
            ShowHospitalityHint("직원: 죄송합니다.", 1.8f);
            yield return new WaitForSeconds(1.8f);
        }

        /// <summary>
        /// 돌발상황이든 일반 지연이든, 손님이 음식을 못 먹고 나갈 때 화면 중앙에
        /// "N번 테이블 서빙 실패" 자막을 잠깐 띄웁니다. 퇴장 애니메이션과 별개로 진행됩니다.
        /// </summary>
        private void ShowServingFailureCaption(int tableId)
        {
            servingFailureCount++;
            StartCoroutine(ShowServingFailureCaptionRoutine(tableId));
        }

        private IEnumerator ShowServingFailureCaptionRoutine(int tableId)
        {
            ShowSubtitle($"{tableId}번 테이블 서빙 실패", SubtitleTone.Danger);
            yield return new WaitForSeconds(ServingFailureCaptionDuration);
            HideSubtitle();
        }

        /// <summary>
        /// 위자드 "돌발상황 설정"에서 사용자가 정한 제한시간을 이 주문 기준으로 가져옵니다
        /// (조리시간 × 배율, 랜덤이면 주문마다 한 번 뽑은 값).
        /// 아직 규칙이 등록되지 않았으면 기본값을 씁니다.
        /// </summary>
        private float GetConfiguredComplaintTimeLimit(TableOrderData order)
        {
            if (complaintRules.Count > 0 && complaintRules[0].Command != null)
            {
                return GetComplaintTimeLimit(complaintRules[0].Command, order);
            }
            return DefaultComplaintTimeLimit;
        }

        /// <summary>
        /// 돌발상황으로 선택되지 않은 일반 테이블도 너무 오래 기다리면
        /// 음식을 못 먹고 화가 나서 퇴장합니다. 돌발상황 실패 퇴장과 동일한 흐름입니다.
        /// </summary>
        private IEnumerator HandleGeneralDelayExit(TableOrderData order)
        {
            if (order == null) yield break;

            int tableId = order.tableId;
            List<TestGuest> tableGuests = activeGuests.FindAll(guest =>
                guest != null && guest.currentTableId == tableId);
            if (tableGuests.Count == 0) yield break;

            missionFailureMessages.Add($"{tableId}번 테이블 | 음식이 너무 늦게 나와요!");
            UpdateSimulationDashboard();

            // 나가기 전에 직원을 불러 혼내고, 직원이 사과하면 나갑니다.
            yield return StartCoroutine(RunDelayScoldScene(tableId, tableGuests, tableGuests[0]));

            // 손님이 일어나 나가기 시작하는 시점에 대화창과 테이블 주문 패널을 바로 정리합니다.
            ClearTableOrderVisuals(tableId);
            ShowServingFailureCaption(tableId);
            AudioManager.Instance.PlayGeneralDelayExit(
                GetTableSoundPosition(tableId, tableGuests[0].transform.position));

            int leavingGuests = 0;
            Vector3 exitPosition = guestSpawnPoint != null
                ? guestSpawnPoint.position
                : transform.position;

            foreach (TestGuest guest in tableGuests)
            {
                if (guest == null) continue;
                guest.SetState(GuestState.Leaving);
                activeGuests.Remove(guest);
                leavingGuests++;
                TestGuest leavingGuest = guest;
                leavingGuest.LeaveRestaurant(exitPosition, () =>
                {
                    if (leavingGuest != null) Destroy(leavingGuest.gameObject);
                }, () => leavingGuests--);
            }

            // 손님 전원이 정문을 나가면 테이블을 비웁니다.
            while (leavingGuests > 0) yield return null;

            if (restaurantTables.TryGetValue(tableId, out RestaurantTable table))
                table.Release();
            tableOccupancies[tableId] = 0;
            // 손님이 완전히 자리를 뜬 뒤에 남아있던 음식(들고 있던 것 포함)을 치웁니다.
            DestroyOrderFoodObjects(order);
            CleanupHospitalityForTable(tableId);
        }

        private void UpdateSimulationDashboard()
        {
            EnsureStatusWindows();

            statusTableRows.Clear();
            List<int> tableIds = new List<int>(tableOrders.Keys);
            tableIds.Sort();
            foreach (int tableId in tableIds)
            {
                TableOrderData order = tableOrders[tableId];
                if (order == null) continue;

                StatusWindows.TableState state = StatusWindows.TableState.Ordered;
                if (order.isCooking) state = StatusWindows.TableState.Cooking;
                if (order.isReady)
                    state = order.isServed ? StatusWindows.TableState.Eating : StatusWindows.TableState.WaitingServe;
                if (order.isFinished) state = StatusWindows.TableState.Done;

                statusTableRows.Add(new StatusWindows.TableRow
                {
                    tableId = tableId,
                    summary = order.BuildSummary(true),
                    state = state,
                    progress = order.Progress,
                    // 주문 금액(2026-11-29, 예전 키오스크 주문 창에서 옮겨 옴): 주문 방식과 상관없이 보입니다.
                    price = OrderTotal(order)
                });
            }

            statusWindows.SetOperation(resolvedComplaintCount, failedComplaintCount, servingFailureCount,
                servingFailureCount > 0, statusTableRows, missionFailureMessages);
            statusWindows.SetKitchenView(inKitchenView);
        }

        private void EnsureStatusWindows()
        {
            if (statusWindows != null) return;
            statusWindows = new GameObject("StatusWindows").AddComponent<StatusWindows>();
        }

        /// <summary>
        /// 주문이 접수될 때마다 주문된 요리 수만 누적합니다. 매출(liveRevenueTotal)은
        /// 여기서 더하지 않습니다 - 손님이 도중에 먹지 않고 나가도 돈이 찍히는 문제가
        /// 있었어서, 실제로 먹고 나갈 때(RecordOrderResult 성공 시)만 반영하도록 옮겼습니다.
        /// </summary>
        private void CountOrderedDishes(TableOrderData order)
        {
            if (order == null) return;

            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null || string.IsNullOrWhiteSpace(unit.menuName)) continue;
                liveOrderedDishCount++;
            }
        }

        private void UpdateRevenueDashboard()
        {
            EnsureStatusWindows();
            statusWindows.SetRevenue(liveRevenueTotal, liveOrderedDishCount);
        }

        // 테이블 주문 현황 패널(EnsureTableOrderPanel / RefreshTableOrderPanel)은
        // SimulationRunner.WorldLabels.cs 로 옮겼습니다(2026-11-23).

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

            // 이미 손에 든 음식이면 다시 집지 않습니다(레이·손가락·충돌체가 한 번에 같이 눌러도 한 번만).
            if (rightHandFood.unit == unit || leftHandFood.unit == unit)
            {
                return;
            }

            // 서빙 카트에 실린 음식이면 카트에서 손으로 꺼냅니다(SimulationRunner.ServingCart.cs).
            // 카트 위 음식은 맨손으로 살짝 터치만 해도 꺼내집니다(핀치 필요 없음).
            if (TryHandleCartFoodPick(tableId, unit, handOrigin))
            {
                return;
            }

            // 맨손(핸드 트래킹)은 스치기만 해서는 집지 않고, 엄지·검지로 집는(핀치) 동작일 때만 집습니다(2026-12-01).
            if (handOrigin != null && IsTrackedHandNotPinching(handOrigin))
            {
                return;
            }

            // 음식은 손에 듭니다. 여러 개를 한 번에 나르려면 든 채로 서빙 카트에 싣습니다(SimulationRunner.ServingCart.cs).

            HeldFoodSlot slot = ResolveFreeHandSlot(handOrigin);
            Debug.Log(
                "[Pickup] handOrigin=" + (handOrigin != null ? handOrigin.name : "NULL") +
                " handRoot=" + (handOrigin != null ? FindHandRoot(handOrigin).name : "-") +
                " rightHolding=" + rightHandFood.isHolding +
                " leftHolding=" + leftHandFood.isHolding +
                " chosenSlot=" + (slot == null ? "NULL"
                    : slot == rightHandFood ? "RIGHT"
                    : slot == leftHandFood ? "LEFT" : "?"));
            if (slot == null)
            {
                // 양손이 이미 요리를 들고 있어 더 집을 수 없습니다.
                return;
            }

            GameObject food = unit.foodObject;
            unit.readyKitchenSlotIndex = -1;

            // 집기 안내 패널이 음식을 따라 손까지 붙어있지 않도록 집는 즉시 지웁니다.
            Transform pickupButton = food.transform.Find("FoodPickupButton");
            if (pickupButton != null)
            {
                Destroy(pickupButton.gameObject);
            }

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

            // 어느 테이블 음식인지 잠깐만 알려 주고 사라집니다(2026-11-23, 예전에는 서빙할 때까지 떠 있었음).
            string pickupHint = $"{unit.menuName}: {tableId}번 테이블 주문입니다.";
            ShowSubtitle(pickupHint);
            StartCoroutine(HideTrayHintLater(pickupHint, PickupHintSeconds));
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
                // handOrigin은 실제로 닿은 콜라이더 자신일 수 있어 이름에 "Left"/"Right"가
                // 없을 수 있습니다. 상위 트랜스폼까지 올라가며 손 루트를 찾습니다.
                string handName = FindHandRoot(handOrigin).name;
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
            // "Left/Right Controller"(XR Interaction Toolkit용 리그)는 이 씬에서
            // 비활성 상태라 GameObject.Find가 항상 실패해 카메라(머리) 위치로
            // 폴백되고, 그 결과 음식이 손이 아니라 머리 쪽에 생성됐습니다.
            // 실제로 활성화되어 추적되는 Meta OVR 리그의 컨트롤러 앵커를 씁니다.
            // 맨손으로 추적 중이면 손 앵커(Left/RightHandAnchor)에, 아니면 컨트롤러 앵커에 붙입니다(2026-12-01).
            string anchorName = isLeftHand ? "Food Hold Anchor Left" : "Food Hold Anchor";

            Transform handAnchor = FindHandAnchor(isLeftHand);
            Transform hand = handAnchor != null
                ? handAnchor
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

        /// <summary>
        /// 한 손으로 든 물건(음식 접시·카드·행주·그릇)을 손바닥 위에 수평으로 받쳐 든 모양으로 맞춥니다(2026-12-01).
        /// 예전에는 컨트롤러 회전을 그대로 따라 손목을 돌리면 접시가 기울거나 손등 쪽으로 넘어갔습니다.
        /// 양손으로 든 물건(물 세트·그릇 쟁반)과 같은 방식으로, 손 위치만 따르고 기울기는 늘 수평입니다.
        /// </summary>
        // ───────────── 맨손(핸드 트래킹)으로 음식 집기 ─────────────

        private const float HandPinchGrabThreshold = 0.8f;
        private const float HandPinchGrabReach = 0.1f;
        private readonly bool[] handFoodPinchWas = new bool[2];

        /// <summary>닿은 것이 맨손으로 추적 중인 손이고, 지금 핀치·주먹을 쥐지 않았으면 true 입니다.</summary>
        private bool IsTrackedHandNotPinching(Transform handOrigin)
        {
            string handName = FindHandRoot(handOrigin).name;
            bool isLeft = handName.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isRight = handName.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isLeft && !isRight) return false;
            if (!HandTrackingBridge.TryGet(isLeft, out float grip, out float pinch)) return false;
            return pinch < 0.6f && grip < 0.6f;
        }

        /// <summary>맨손의 엄지 끝·검지 끝 가운데(집는 점)와 손목 위치입니다.</summary>
        private static bool TryGetPinchPoint(bool isLeft, out Vector3 pinchPoint, out Vector3 wrist)
        {
            return TryGetPinchPoint(isLeft, out pinchPoint, out wrist, out _);
        }

        /// <summary>
        /// 집는 점, 손목, 그리고 손바닥 가로 방향(검지 뿌리 → 새끼 뿌리)입니다. 가로 방향은 손을 옆으로 돌린 정도(롤)를 잴 때 씁니다.
        /// </summary>
        private static bool TryGetPinchPoint(bool isLeft, out Vector3 pinchPoint, out Vector3 wrist, out Vector3 palmAcross)
        {
            pinchPoint = wrist = palmAcross = Vector3.zero;
            if (!HandTrackingBridge.TryGetBones(isLeft, out var bones, out bool xr)) return false;

            OVRSkeleton.BoneId indexBaseId = xr ? OVRSkeleton.BoneId.XRHand_IndexProximal : OVRSkeleton.BoneId.Hand_Index1;
            OVRSkeleton.BoneId pinkyBaseId = xr ? OVRSkeleton.BoneId.XRHand_LittleProximal : OVRSkeleton.BoneId.Hand_Pinky1;
            if (bones.TryGetValue(indexBaseId, out Transform indexBase) && bones.TryGetValue(pinkyBaseId, out Transform pinkyBase) &&
                indexBase != null && pinkyBase != null)
            {
                palmAcross = pinkyBase.position - indexBase.position;
            }

            OVRSkeleton.BoneId thumbId = xr ? OVRSkeleton.BoneId.XRHand_ThumbTip : OVRSkeleton.BoneId.Hand_ThumbTip;
            OVRSkeleton.BoneId indexId = xr ? OVRSkeleton.BoneId.XRHand_IndexTip : OVRSkeleton.BoneId.Hand_IndexTip;
            OVRSkeleton.BoneId wristId = xr ? OVRSkeleton.BoneId.XRHand_Wrist : OVRSkeleton.BoneId.Hand_WristRoot;
            if (!bones.TryGetValue(thumbId, out Transform thumb) || !bones.TryGetValue(indexId, out Transform index) ||
                !bones.TryGetValue(wristId, out Transform wristBone) ||
                thumb == null || index == null || wristBone == null) return false;

            pinchPoint = (thumb.position + index.position) * 0.5f;
            wrist = wristBone.position;
            return true;
        }

        /// <summary>
        /// 맨손으로 완성 음식(주방 접시·카트 위) 가까이에서 엄지·검지를 맞대면(핀치) 그 손으로 집습니다.
        /// 집은 음식은 엄지·검지 사이에 그릇 가장자리가 끼인 모양으로 들립니다(UpdateSingleHandHoldPose).
        /// </summary>
        private void UpdateHandFoodPinchGrab()
        {
            for (int hand = 0; hand < 2; hand++)
            {
                bool isLeft = hand == 0;
                if (!HandTrackingBridge.TryGet(isLeft, out _, out float pinch))
                {
                    handFoodPinchWas[hand] = false;
                    continue;
                }

                bool pinching = pinch >= HandPinchGrabThreshold;
                bool justPinched = pinching && !handFoodPinchWas[hand];
                handFoodPinchWas[hand] = pinching;
                if (!justPinched) continue;

                HeldFoodSlot own = isLeft ? leftHandFood : rightHandFood;
                if (own.isHolding) continue;
                if (!TryGetPinchPoint(isLeft, out Vector3 pinchPoint, out _)) continue;

                FoodOrderUnit best = null;
                int bestTable = -1;
                float bestDistance = HandPinchGrabReach;
                foreach (TableOrderData order in tableOrders.Values)
                {
                    if (order == null) continue;
                    foreach (FoodOrderUnit unit in order.units)
                    {
                        if (unit == null || !unit.isReady || unit.isServed || unit.foodObject == null) continue;
                        if (rightHandFood.unit == unit || leftHandFood.unit == unit) continue;
                        Bounds bounds = GetRendererBounds(unit.foodObject);
                        float distance = Vector3.Distance(bounds.ClosestPoint(pinchPoint), pinchPoint);
                        if (distance <= bestDistance)
                        {
                            bestDistance = distance;
                            best = unit;
                            bestTable = order.tableId;
                        }
                    }
                }

                if (best != null)
                {
                    Transform handAnchor = FindHandAnchor(isLeft);
                    PickupTableOrder(bestTable, best, handAnchor);
                }
            }
        }

        // 한 손으로 든 음식: 손목을 이 각도(도) 넘게 옆으로 돌린 채 SpillHoldSeconds 가 지나면 쏟아집니다.
        private const float SingleHandSpillAngle = 55f;
        // 추적이 잠깐 튀는 것으로 쏟아지지 않게, 기운 상태가 이만큼(초) 이어져야 쏟습니다.
        private const float SpillHoldSeconds = 0.25f;
        private readonly float[] singleHandTiltTime = new float[2];
        // 맨손으로 집은 음식: 집었을 때보다 이 각도(도) 넘게 더 기울이면 쏟아집니다.
        private const float HandHoldSpillAngle = 50f;
        // 맨손으로 집은 순간 '위쪽(수평 그릇의 위)'을 손 기준 좌표로 기억한 값과, 그때 든 음식
        private readonly Vector3[] handHoldUpLocal = new Vector3[2];
        private readonly GameObject[] handHoldBaselineFood = new GameObject[2];

        private void UpdateSingleHandHoldPose()
        {
            if (rightHandFood.foodObj != null && rightHandFood.foodObj == leftHandFood.foodObj) return;

            HeldFoodSlot[] slots = { rightHandFood, leftHandFood };
            for (int s = 0; s < slots.Length; s++)
            {
                HeldFoodSlot slot = slots[s];
                if (!slot.isHolding || slot.foodObj == null)
                {
                    singleHandTiltTime[s] = 0f;
                    continue;
                }

                Transform anchor = slot.foodObj.transform.parent;
                if (anchor == null || !anchor.name.StartsWith("Food Hold Anchor")) continue;
                Transform hand = anchor.parent;
                if (hand == null || !(hand.name.EndsWith("ControllerAnchor") || hand.name.EndsWith("HandAnchor"))) continue;

                // 맨손으로 든 행주: 손바닥 밑에 납작하게 깔고, 닦을 테이블 위에서는 상판에 붙여 문지르게 합니다.
                bool isLeftHandSlot = slot == leftHandFood;
                HospitalityItem heldItem = slot.foodObj.GetComponent<HospitalityItem>();
                if (heldItem != null && heldItem.kind == HospitalityItem.Kind.Towel &&
                    HandTrackingBridge.TryGet(isLeftHandSlot, out _, out _))
                {
                    PlaceBareHandTowel(slot.foodObj, hand, isLeftHandSlot, heldItem.tableId);
                    singleHandTiltTime[s] = 0f;
                    continue;
                }

                // 맨손(핸드 트래킹): 그릇을 손에 단단히 쥔 것처럼, 손을 기울이면 그릇도 같이 기울고 너무 기울면 쏟아집니다.
                // 기준은 집은 순간의 손 회전입니다. 그때 수평이던 그릇의 '위쪽'이 지금 얼마나 기울었는지(어느 방향이든)를 봅니다.
                // 손 앵커 회전만 쓰므로 손가락 뼈를 못 읽는 순간에도 기울기는 계속 잽니다(2026-12-01).
                bool isLeftSlot = slot == leftHandFood;
                if (hand.name.EndsWith("HandAnchor") || HandTrackingBridge.TryGet(isLeftSlot, out _, out _))
                {
                    if (handHoldBaselineFood[s] != slot.foodObj)
                    {
                        handHoldBaselineFood[s] = slot.foodObj;
                        handHoldUpLocal[s] = Quaternion.Inverse(hand.rotation) * Vector3.up;
                    }
                    Vector3 bowlUp = hand.rotation * handHoldUpLocal[s];
                    float handTilt = Vector3.Angle(bowlUp, Vector3.up);

                    bool hasPinch = TryGetPinchPoint(isLeftSlot, out Vector3 pinchPoint, out Vector3 wristPoint);
                    Vector3 outward = hasPinch ? pinchPoint - wristPoint : hand.forward;
                    outward.y = 0f;
                    if (outward.sqrMagnitude < 0.0001f) outward = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
                    outward.y = 0f;
                    outward.Normalize();
                    Vector3 gripPoint = hasPinch ? pinchPoint : hand.position;

                    Quaternion handLevel = Quaternion.LookRotation(outward, Vector3.up);
                    float handRadius = GetHoldRadius(slot.foodObj, handLevel);
                    slot.foodObj.transform.rotation = Quaternion.FromToRotation(Vector3.up, bowlUp) * handLevel;
                    Bounds pinched = GetRendererBounds(slot.foodObj);
                    Vector3 pinchCenter = gripPoint + outward * Mathf.Max(0.01f, handRadius - 0.01f);
                    float pinchBottom = gripPoint.y - 0.02f;
                    slot.foodObj.transform.position += new Vector3(
                        pinchCenter.x - pinched.center.x,
                        pinchBottom - pinched.min.y,
                        pinchCenter.z - pinched.center.z);

                    if (slot.unit == null || slot.orderTableId < 0) continue;
                    singleHandTiltTime[s] = handTilt > HandHoldSpillAngle ? singleHandTiltTime[s] + Time.deltaTime : 0f;
                    if (singleHandTiltTime[s] >= SpillHoldSeconds)
                    {
                        singleHandTiltTime[s] = 0f;
                        handHoldBaselineFood[s] = null;
                        SpillHeldFood(slot);
                    }
                    continue;
                }
                handHoldBaselineFood[s] = null;

                Vector3 forward = hand.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f && Camera.main != null)
                {
                    forward = Camera.main.transform.forward;
                    forward.y = 0f;
                }
                if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
                forward.Normalize();

                // 손목을 옆으로 돌린 만큼(롤) 접시도 기웁니다. 앞뒤로 숙이는 것(피치)은 쥐는 자세마다 달라서 보지 않습니다.
                float roll = Mathf.Asin(Mathf.Clamp(hand.right.y, -1f, 1f)) * Mathf.Rad2Deg;
                bool tracked = Camera.main == null ||
                               Vector3.Distance(hand.position, Camera.main.transform.position) < 1.2f;
                if (!tracked) roll = 0f;

                // 접시 가장자리를 손으로 쥔 모양(2026-12-01): 컨트롤러 위에 얹으면 손등에 붙은 것처럼 보여서,
                // 접시를 손 앞쪽으로 내밀어 손이 접시의 가까운 테두리를 잡고 있게 둡니다(엄지가 위, 손가락이 아래).
                Quaternion level = Quaternion.LookRotation(forward, Vector3.up);
                float radius = GetHoldRadius(slot.foodObj, level);
                slot.foodObj.transform.rotation = level * Quaternion.Euler(0f, 0f, roll);
                Bounds held = GetRendererBounds(slot.foodObj);
                Vector3 rimCenter = hand.position + forward * (radius + 0.02f);
                float bottomY = hand.position.y - 0.035f;
                slot.foodObj.transform.position += new Vector3(
                    rimCenter.x - held.center.x,
                    bottomY - held.min.y,
                    rimCenter.z - held.center.z);

                // 음식만 쏟아집니다(카드·행주·치울 그릇은 그대로).
                if (slot.unit == null || slot.orderTableId < 0) continue;
                singleHandTiltTime[s] = Mathf.Abs(roll) > SingleHandSpillAngle ? singleHandTiltTime[s] + Time.deltaTime : 0f;
                if (singleHandTiltTime[s] >= SpillHoldSeconds)
                {
                    singleHandTiltTime[s] = 0f;
                    SpillHeldFood(slot);
                }
            }
        }

        /// <summary>
        /// 맨손으로 든 행주를 손바닥 밑에 납작하게 둡니다(2026-12-01). 손이 닦을 테이블 위 가까이(상판 위 12cm 안,
        /// 상판 아래로 손이 파고들어도 포함)에 오면 행주를 상판 위에 붙여, 손을 문지르는 만큼 테이블 위를 미끄러지게 합니다.
        /// 예전에는 그릇처럼 손 앞으로 내밀고 손 기울기를 따라 기울어서, 손바닥으로 문질러도 행주가 테이블에 닿지 않았습니다.
        /// </summary>
        private void PlaceBareHandTowel(GameObject towel, Transform hand, bool isLeft, int tableId)
        {
            Vector3 palm;
            Vector3 outward;
            if (TryGetPinchPoint(isLeft, out Vector3 pinchPoint, out Vector3 wristPoint))
            {
                palm = Vector3.Lerp(wristPoint, pinchPoint, 0.45f);
                outward = pinchPoint - wristPoint;
            }
            else
            {
                palm = hand.position;
                outward = hand.forward;
            }
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.0001f) outward = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            outward.y = 0f;
            outward.Normalize();

            towel.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);
            Bounds bounds = GetRendererBounds(towel);

            float bottomY = palm.y - 0.015f - bounds.size.y;
            if (wipeProgress.ContainsKey(tableId))
            {
                Vector3 top = GetTableCenterTop(tableId);
                float surface = GetTableTopSurfaceY(tableId, top.y);
                Vector2 flat = new Vector2(palm.x - top.x, palm.z - top.z);
                float height = palm.y - surface;
                if (flat.magnitude <= GetTableTopRadius(tableId) + 0.05f && height <= 0.12f && height >= -0.25f)
                {
                    bottomY = surface + 0.002f;
                }
            }

            towel.transform.position += new Vector3(palm.x - bounds.center.x, bottomY - bounds.min.y, palm.z - bounds.center.z);
        }

        // 한 손으로 든 물건의 반지름(위에서 본 크기의 절반). 기울기에 따라 흔들리지 않게 처음 한 번 수평 자세로 잽니다.
        private readonly Dictionary<GameObject, float> holdRadiusCache = new Dictionary<GameObject, float>();

        private float GetHoldRadius(GameObject target, Quaternion level)
        {
            if (holdRadiusCache.TryGetValue(target, out float cached)) return cached;
            if (holdRadiusCache.Count > 32) holdRadiusCache.Clear();

            Quaternion saved = target.transform.rotation;
            target.transform.rotation = level;
            Bounds bounds = GetRendererBounds(target);
            target.transform.rotation = saved;

            float radius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 0.03f, 0.25f);
            holdRadiusCache[target] = radius;
            return radius;
        }

        /// <summary>
        /// 손에 든 음식을 너무 기울여 쏟았습니다. 감점하고 그 요리를 처음부터 다시 조리합니다(2026-12-01).
        /// </summary>
        private void SpillHeldFood(HeldFoodSlot slot)
        {
            FoodOrderUnit unit = slot.unit;
            int tableId = slot.orderTableId;
            GameObject food = slot.foodObj;

            slot.orderTableId = -1;
            slot.unit = null;
            slot.foodObj = null;
            slot.isHolding = false;
            slot.isServed = false;
            if (food != null) Destroy(food);

            hospitalitySpillCount++;
            ServiceEvaluator.AddPenalty("Spill", 5, $"{tableId}번 테이블 {unit.menuName}을(를) 쏟았습니다.");
            XRControllerInputBootstrap.SendHaptic(true, 0.8f, 0.2f);
            XRControllerInputBootstrap.SendHaptic(false, 0.8f, 0.2f);
            ShowTrayHint($"{unit.menuName}을(를) 쏟았어요!\n다시 조리합니다.");

            if (!tableOrders.TryGetValue(tableId, out TableOrderData order) || order == null) return;
            unit.foodObject = null;
            unit.readyKitchenSlotIndex = -1;
            unit.isReady = false;
            unit.isCooking = false;
            unit.isServed = false;
            StartCoroutine(CookSingleUnit(order, unit));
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
                    $"잘못된 테이블입니다. {unit.menuName}은 {order.tableId}번 테이블 주문입니다."
                );
                return;
            }

            if (!restaurantTables.TryGetValue(tableId,
                    out RestaurantTable targetTable))
            {
                ShowSubtitle($"{tableId}번 테이블 배치 정보를 찾지 못했습니다.");
                return;
            }

            Transform point = targetTable.GetFoodPoint(unit.guestSeatIndex);
            if (point == null)
            {
                ShowSubtitle(
                    $"{tableId}번 테이블 Seat_{unit.guestSeatIndex}의 FoodPoint가 없습니다.");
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

            EatingStyleSet eatingStyles = LoadEatingStyles();
            foreach (TestGuest guest in tableGuests)
            {
                guest.SetState(GuestState.Eating);
                // 손님마다 자기가 주문한 메뉴에 맞게 먹습니다(국물은 숟가락, 면은 젓가락 등).
                string menu = GetGuestMenuName(order, guest);
                EatingStyleSet.Style style = eatingStyles != null
                    ? eatingStyles.Resolve(menu)
                    : EatingStyleSet.Style.KnifeFork;
                guest.PlayEatingAnimation(style, eatingStyles);
            }

            if (tableGuests.Count > 0)
            {
                CreateGuestSubtitleUI(tableGuests[0].transform);
                ShowGuestSubtitle($"손님: {order.BuildSummary()} 잘 먹겠습니다!");
            }

            yield return new WaitForSeconds(ResolveEatingDuration(order));
            HideGuestSubtitle();

            // 손님이 일어나기 전에(아직 식사 중 상태일 때) 성공 여부를 정해 둡니다.
            bool orderSucceeded = !order.incidentFailed &&
                tableGuests.Count > 0 && tableGuests.TrueForAll(guest =>
                    guest != null && guest.State == GuestState.Eating);

            // 응대 체험: 다 먹은 뒤 계산합니다. 매출은 계산이 끝난 다음에 반영합니다.
            // - 결제 방식 '카운터 결제': 팀이 계산대(단상)로 걸어가 계산하고, 비워진 테이블은 그동안 치울 수 있습니다.
            //   (계산대를 못 찾으면 테이블에서 카드로 계산)
            // - 결제 방식 '키오스크': 키오스크에서 이미 결제했으므로 예전처럼 계산 없이 나갑니다.
            bool podiumCheckout = UsePodiumCheckout;
            bool clearingDone = false;
            Debug.Log($"[Hospitality] {order.tableId}번 테이블 식사 끝 · 계산 방식: " +
                      (podiumCheckout ? "계산대" : IsCounterPaymentMode ? "테이블(계산대 없음)" : "키오스크(계산 없음)"));
            if (podiumCheckout)
            {
                StartCoroutine(RunTableClearingThen(order, () => clearingDone = true));
                yield return StartCoroutine(RunPodiumCheckout(order, tableGuests));
            }
            else if (IsCounterPaymentMode)
            {
                yield return StartCoroutine(RunCheckout(order, tableGuests));
            }

            RecordOrderResult(order, orderSucceeded);
            HideGuestSubtitle();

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
                        },
                        () => leavingGuests--
                    );
                }
            }

            // 손님 전원이 정문을 나가면 테이블을 비웁니다.
            while (leavingGuests > 0)
            {
                yield return null;
            }

            order.isEating = false;
            order.isFinished = true;

            // 응대 체험: 그릇을 퇴식구로 치우고 테이블을 닦아야 테이블이 비워집니다.
            // useHospitalitySteps 가 꺼져 있으면 바로 끝납니다. 계산대 계산이면 이미 치우는 중이라 끝나기만 기다립니다.
            if (podiumCheckout)
            {
                while (!clearingDone) yield return null;
            }
            else
            {
                yield return StartCoroutine(RunTableClearing(order));
            }

            if (restaurantTables.ContainsKey(order.tableId))
            {
                restaurantTables[order.tableId].Release();
            }

            tableOccupancies[order.tableId] = 0;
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
                RecordOrderResult(order, false);
            }

            GameObject panel;
            if (tableOrderPanelObjects.TryGetValue(tableId, out panel) && panel != null)
            {
                Destroy(panel);
            }

            tableOrderPanelObjects.Remove(tableId);
            tableOrderPanelUis.Remove(tableId);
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

        private EatingStyleSet eatingStyleSet;
        private bool eatingStyleSetLoaded;

        /// <summary>Resources/EatingStyleSet(메뉴별 식사 동작). 없으면 null 이고 모두 기본 동작으로 먹습니다.</summary>
        private EatingStyleSet LoadEatingStyles()
        {
            if (!eatingStyleSetLoaded)
            {
                eatingStyleSetLoaded = true;
                eatingStyleSet = Resources.Load<EatingStyleSet>(EatingStyleSet.ResourcePath);
            }
            return eatingStyleSet;
        }

        /// <summary>이 손님이 주문한 메뉴 이름(좌석 번호로 찾음). 못 찾으면 테이블 첫 메뉴입니다.</summary>
        private static string GetGuestMenuName(TableOrderData order, TestGuest guest)
        {
            if (order?.units == null || order.units.Count == 0) return null;
            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit != null && guest != null && unit.guestSeatIndex == guest.seatIndex) return unit.menuName;
            }
            return order.units[0]?.menuName;
        }

        private float ResolveEatingDuration(TableOrderData order)
        {
            float maxEat = 0f;
            if (order?.units != null)
            {
                for (int i = 0; i < order.units.Count; i++)
                {
                    FoodOrderUnit unit = order.units[i];
                    if (unit != null && unit.eatDuration > 0f)
                        maxEat = Mathf.Max(maxEat, unit.eatDuration);
                }
            }

            if (maxEat > 0f)
                return Mathf.Max(1f, maxEat);
            return Mathf.Max(1f, tableEatingDuration);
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
