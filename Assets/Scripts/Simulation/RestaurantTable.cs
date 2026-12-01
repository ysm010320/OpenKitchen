using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Simulation
{
    /// <summary>자동 생성된 좌석과 씬의 실제 의자를 연결했음. 세트 이름을 우선 사용합니다.</summary>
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
        private static int cachedPlateSceneHandle = -1;
        private static readonly List<Transform> cachedPlateRoots = new List<Transform>();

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

        private const float ChatterVolume = 0.4f;
        private const float ChatterFadeInSeconds = 3f;
        private const float ChatterFadeOutSeconds = 0.5f;
        private const float ChatterMinDistance = 1f;
        private const float ChatterMaxDistance = 15f;

        private AudioSource chatterSource;
        private Coroutine chatterRoutine;

        public void Initialize(int id, int seatCapacity)
        {
            tableId = id;
            capacity = Mathf.Max(0, seatCapacity);

            // 이전 실행이나 씬 저장 과정에서 남은 가상 좌석 참조를 사용하지 않고,
            // 현재 1층에 놓인 실제 의자 배치로 매번 다시 계산합니다.
            seats.Clear();
            CreateSeatPoints();

            // 테이블의 정원은 추정값(4/6석)이 아니라 1층에 실제 배치된
            // 의자 프리팹의 개수와 항상 같아야 합니다.
            capacity = seats.Count;

            CollectFoodPoints();
            AlignFoodPointsToScenePlates();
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

        /// <summary>
        /// 팀 전원이 앉은 뒤 이 테이블 위치에서 웅성거리는 소리를 3D로 반복 재생합니다.
        /// 앉아 있던 손님 중 한 명이라도 일어나면 소리를 줄여 끕니다.
        /// </summary>
        public void StartChatter(UnityEngine.Audio.AudioResource resource, List<TestGuest> team)
        {
            List<TestGuest> seatedGuests = team.FindAll(guest => guest != null && guest.IsSeated);
            if (resource == null || seatedGuests.Count == 0) return;

            if (chatterRoutine != null) StopCoroutine(chatterRoutine);
            chatterRoutine = StartCoroutine(RunChatter(resource, seatedGuests));
        }

        private IEnumerator RunChatter(UnityEngine.Audio.AudioResource resource, List<TestGuest> seatedGuests)
        {
            AudioSource source = GetChatterSource();
            source.transform.position = GetSeatCenter();
            source.resource = resource;
            source.volume = 0f;

            // 여러 테이블의 소리가 똑같이 겹치지 않도록 시작 지점을 다르게 합니다.
            if (resource is AudioClip clip)
            {
                source.time = Random.Range(0f, clip.length * 0.9f);
            }

            source.Play();

            float fadeInSpeed = ChatterVolume / ChatterFadeInSeconds;
            while (seatedGuests.TrueForAll(guest => guest != null && guest.IsSeated))
            {
                source.volume = Mathf.MoveTowards(source.volume, ChatterVolume, fadeInSpeed * Time.deltaTime);
                yield return null;
            }

            float fadeOutSpeed = ChatterVolume / ChatterFadeOutSeconds;
            while (source.volume > 0f)
            {
                source.volume = Mathf.MoveTowards(source.volume, 0f, fadeOutSpeed * Time.deltaTime);
                yield return null;
            }

            source.Stop();
            chatterRoutine = null;
        }

        private AudioSource GetChatterSource()
        {
            if (chatterSource != null) return chatterSource;

            GameObject chatterObject = new GameObject("TableChatter");
            chatterObject.transform.SetParent(transform, false);

            chatterSource = chatterObject.AddComponent<AudioSource>();
            chatterSource.playOnAwake = false;
            chatterSource.loop = true;
            chatterSource.spatialBlend = 1f;
            chatterSource.dopplerLevel = 0f;
            chatterSource.rolloffMode = AudioRolloffMode.Linear;
            chatterSource.minDistance = ChatterMinDistance;
            chatterSource.maxDistance = ChatterMaxDistance;
            return chatterSource;
        }

        private Vector3 GetSeatCenter()
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (Transform seat in seats)
            {
                if (seat == null) continue;
                sum += seat.position;
                count++;
            }

            return count > 0 ? sum / count : transform.position;
        }

        public void ShowOrderButton()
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

            // 1인칭 HUD 창과 같은 디자인(파란 둥근 버튼 + HiKR 흰 글자, 2026-11-23)
            Image image = buttonObject.AddComponent<Image>();
            WizardSkin.MakeRounded(image, 24);
            image.color = HudTheme.Get(HudTheme.Role.AccentFill);

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            WizardSkin.TintTransition(button);
            button.onClick.AddListener(RequestOrder);
            AudioManager.BindButtonClick(button);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(buttonObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
            text.font = HudWindow.HudFont;
            text.text = "주문 받기";
            text.fontSize = 40;
            text.fontStyle = FontStyles.Bold;
            text.color = HudTheme.Get(HudTheme.Role.OnAccent);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;

            // 테이블·손님에 가려지지 않게 맨 위에 그립니다.
            WorldUiOverlay.Apply(orderCanvasObject);

            // 레이와 손가락 누르기 모두 Meta Interaction SDK 가 맡습니다(2026-11-23).
            // 예전에는 손가락을 TouchOrderTrigger(충돌체)로만 받았는데, SDK 손에는 충돌 판정이 없어 핸드트래킹으로 눌리지 않았습니다.
            // 두 번 눌려도 주문 요청은 한 번만 됩니다(OrderRequested 표시만 켬).
            // 여백 30px(약 12cm): 멀리서 레이로 겨눌 때 버튼 가장자리를 살짝 벗어나도 눌리게 합니다.
            IsdkCanvasInput.Attach(canvas, 30f, enablePoke: true);
        }

        private GameObject kioskObject;

        /// <summary>
        /// 키오스크 주문 모드에서 식탁 위에 탁상형(태블릿) 키오스크를 놓습니다(2026-11-23). 실제 모델이 생기면 교체합니다.
        /// 예전에는 테이블 기준점에서 0.9m 옆 바닥에 세웠는데, 작은 테이블은 기준점이 상판 가운데가 아니라서
        /// 의자 사이 등 엉뚱한 곳에 서 있었습니다.
        /// </summary>
        public void ShowKiosk()
        {
            if (kioskObject != null)
            {
                kioskObject.SetActive(true);
                return;
            }

            GetKioskPlacement(out Vector3 worldPosition, out Quaternion worldRotation);
            kioskObject = new GameObject($"Kiosk_Table{tableId}");
            kioskObject.transform.SetParent(transform, false);
            kioskObject.transform.SetPositionAndRotation(worldPosition, worldRotation);

            Color frame = new Color(0.16f, 0.17f, 0.2f);
            CreateKioskPart(kioskObject.transform, PrimitiveType.Cube, "Base",
                new Vector3(0f, 0.01f, -0.02f), new Vector3(0.14f, 0.02f, 0.1f), frame);
            CreateKioskPart(kioskObject.transform, PrimitiveType.Cube, "Neck",
                new Vector3(0f, 0.06f, -0.03f), new Vector3(0.03f, 0.1f, 0.03f), frame);

            // 화면을 손님 쪽(+Z)으로 두고 위를 15도 뒤로 눕힙니다.
            Transform tablet = new GameObject("Tablet").transform;
            tablet.SetParent(kioskObject.transform, false);
            tablet.localPosition = new Vector3(0f, 0.1f, -0.03f);
            tablet.localRotation = Quaternion.Euler(-15f, 0f, 0f);

            CreateKioskPart(tablet, PrimitiveType.Cube, "Body",
                new Vector3(0f, 0.09f, 0f), new Vector3(0.26f, 0.18f, 0.015f), frame);
            BuildKioskScreen(tablet);
        }

        // ───────────── 키오스크 화면(주문 UI, 2026-11-23) ─────────────

        public enum KioskScreenState { Idle, Ordering, Ordered }

        // 화면 0.235m x 0.155m 에 470x310px 캔버스를 0.0005 배율로 붙입니다.
        private const float KioskScreenWidth = 470f;
        private const float KioskScreenHeight = 310f;
        private const float KioskScreenScale = 0.0005f;
        private const float KioskPad = 18f;

        private static readonly string[] KioskOrderStateNames = { "조리 대기", "조리 중", "서빙 대기", "식사 중", "완료" };
        private static readonly HudTheme.Role[] KioskOrderStateFills =
        {
            HudTheme.Role.Row, HudTheme.Role.InfoFill, HudTheme.Role.WarnFill, HudTheme.Role.GoodFill, HudTheme.Role.Row
        };
        private static readonly HudTheme.Role[] KioskOrderStateTexts =
        {
            HudTheme.Role.TextSub, HudTheme.Role.OnInfo, HudTheme.Role.OnWarn, HudTheme.Role.OnGood, HudTheme.Role.TextSub
        };

        private HudWindow kioskScreen;
        private Image kioskChip;
        private TextMeshProUGUI kioskChipText;
        private TextMeshProUGUI kioskTitle;
        private TextMeshProUGUI kioskBody;
        private RectTransform kioskFooter;
        private TextMeshProUGUI kioskTotal;
        private KioskScreenState kioskShownState = (KioskScreenState)(-1);
        private string kioskShownSummary;
        private int kioskShownTotal = -1;
        private int kioskShownOrderState = -1;

        /// <summary>태블릿 화면 위에 주문 화면(HUD 창과 같은 디자인)을 붙입니다.</summary>
        private void BuildKioskScreen(Transform tablet)
        {
            kioskScreen = HudWindow.Create("KioskScreen", new Vector2(KioskScreenWidth, KioskScreenHeight));
            kioskScreen.SetMoveBarVisible(false);

            // 화면은 손님 쪽(+Z)을 봅니다. 캔버스는 앞면이 -Z 쪽이라 180도 돌립니다.
            // 캔버스는 이동 막대 자리(28px)만큼 아래로 크므로 그만큼 올려 화면 가운데에 맞춥니다.
            Transform root = kioskScreen.transform;
            root.SetParent(tablet, false);
            root.localPosition = new Vector3(0f, 0.09f - 14f * KioskScreenScale, 0.0085f);
            root.localRotation = Quaternion.Euler(0f, 180f, 0f);
            root.localScale = Vector3.one * KioskScreenScale;

            RectTransform content = kioskScreen.Content;
            float inner = KioskScreenWidth - KioskPad * 2f;

            Image badge = kioskScreen.AddImage(content, new Rect(KioskPad, 16f, 112f, 36f), HudTheme.Role.InfoFill, 10);
            kioskScreen.AddText(badge.rectTransform, new Rect(0f, 0f, 112f, 36f), $"{tableId}번 테이블", 18f,
                HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);
            kioskChip = kioskScreen.AddImage(content, new Rect(KioskScreenWidth - KioskPad - 112f, 16f, 112f, 36f),
                HudTheme.Role.Row, 18);
            kioskChipText = kioskScreen.AddText(kioskChip.rectTransform, new Rect(0f, 0f, 112f, 36f), "", 18f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center, true);

            kioskTitle = kioskScreen.AddText(content, new Rect(KioskPad, 66f, inner, 44f), "", 30f,
                HudTheme.Role.Title, TextAlignmentOptions.MidlineLeft, true);
            kioskBody = kioskScreen.AddText(content, new Rect(KioskPad, 114f, inner, 120f), "", 22f,
                HudTheme.Role.Text, TextAlignmentOptions.TopLeft);

            kioskFooter = kioskScreen.AddGroup(content, new Rect(KioskPad, 238f, inner, 56f), "Footer");
            kioskScreen.AddImage(kioskFooter, new Rect(0f, 0f, inner, 2f), HudTheme.Role.Line, 0);
            kioskScreen.AddText(kioskFooter, new Rect(0f, 10f, 120f, 40f), "합계", 20f,
                HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
            kioskTotal = kioskScreen.AddText(kioskFooter, new Rect(inner - 240f, 10f, 240f, 40f), "", 28f,
                HudTheme.Role.Number, TextAlignmentOptions.MidlineRight, true);

            // 실제 물건 화면이므로 기본 레이어에 두고(주방 패스스루에서는 안 보임), 테이블·손님에 가려지는 게 맞습니다.
            SetLayerRecursive(root, 0);
            SetKioskScreen(KioskScreenState.Idle, null, 0, -1);
        }

        private static void SetLayerRecursive(Transform target, int layer)
        {
            target.gameObject.layer = layer;
            foreach (Transform child in target) SetLayerRecursive(child, layer);
        }

        /// <summary>
        /// 키오스크 화면을 바꿉니다. 바뀐 값이 있을 때만 다시 그립니다.
        /// orderState: 0 조리 대기, 1 조리 중, 2 서빙 대기, 3 식사 중, 4 완료(주문 완료 상태에서만 씀).
        /// </summary>
        public void SetKioskScreen(KioskScreenState state, string summary, int total, int orderState)
        {
            if (kioskScreen == null) return;
            if (state == kioskShownState && summary == kioskShownSummary && total == kioskShownTotal &&
                orderState == kioskShownOrderState)
            {
                return;
            }

            kioskShownState = state;
            kioskShownSummary = summary;
            kioskShownTotal = total;
            kioskShownOrderState = orderState;

            HudTheme.Role chipFill = HudTheme.Role.Row;
            HudTheme.Role chipText = HudTheme.Role.TextSub;
            switch (state)
            {
                case KioskScreenState.Idle:
                    kioskChipText.text = "대기";
                    kioskTitle.text = "어서 오세요";
                    kioskBody.text = "화면을 눌러 메뉴를 골라 주세요.";
                    kioskFooter.gameObject.SetActive(false);
                    break;

                case KioskScreenState.Ordering:
                    kioskChipText.text = "주문 중";
                    chipFill = HudTheme.Role.WarnFill;
                    chipText = HudTheme.Role.OnWarn;
                    kioskTitle.text = "메뉴를 고르고 있어요";
                    kioskBody.text = "주문이 들어가면 주방으로 바로 전달돼요.";
                    kioskFooter.gameObject.SetActive(false);
                    break;

                default:
                    int index = Mathf.Clamp(orderState, 0, KioskOrderStateNames.Length - 1);
                    kioskChipText.text = KioskOrderStateNames[index];
                    chipFill = KioskOrderStateFills[index];
                    chipText = KioskOrderStateTexts[index];
                    kioskTitle.text = "주문 완료";
                    kioskBody.text = summary ?? "";
                    kioskTotal.text = $"{total:N0}원";
                    kioskFooter.gameObject.SetActive(true);
                    break;
            }

            kioskScreen.SetRole(kioskChip, chipFill);
            kioskScreen.SetRole(kioskChipText, chipText);
        }

        /// <summary>
        /// 식탁 상판 위에서 키오스크 자리를 고릅니다. 상판 가장자리(둥근 상판도 벗어나지 않게 타원 둘레)를 돌면서
        /// 의자(SeatPoints)에서 가장 먼 곳을 고릅니다. 원형 테이블은 의자 사이 빈 쪽, 긴 테이블은 끝 쪽이 됩니다.
        /// 화면은 상판 가운데(손님 쪽)를 보게 합니다.
        /// </summary>
        private void GetKioskPlacement(out Vector3 position, out Quaternion rotation)
        {
            const float Inset = 0.16f;
            const float AngleStep = 5f;

            Transform lod = transform.Find("LOD_0");
            Renderer top = lod != null ? lod.GetComponentInChildren<Renderer>() : null;
            if (top == null)
            {
                position = transform.position + Vector3.up * 0.9f;
                rotation = transform.rotation;
                return;
            }

            Bounds bounds = top.bounds;
            Vector3 center = bounds.center;
            float halfX = Mathf.Max(0.05f, bounds.extents.x - Inset);
            float halfZ = Mathf.Max(0.05f, bounds.extents.z - Inset);

            // 피할 지점: 의자 자리. 없으면 음식 놓는 자리.
            List<Vector3> avoidPoints = new List<Vector3>();
            Transform seatRoot = transform.Find("SeatPoints");
            if (seatRoot != null)
            {
                foreach (Transform point in seatRoot) avoidPoints.Add(point.position);
            }
            if (avoidPoints.Count == 0)
            {
                Transform foodRoot = transform.Find("FoodPoints");
                if (foodRoot != null)
                {
                    foreach (Transform point in foodRoot) avoidPoints.Add(point.position);
                }
            }

            Vector3 best = center;
            float bestScore = float.MinValue;
            for (float angle = 0f; angle < 360f; angle += AngleStep)
            {
                float radians = angle * Mathf.Deg2Rad;
                Vector3 candidate = new Vector3(
                    center.x + Mathf.Cos(radians) * halfX, 0f, center.z + Mathf.Sin(radians) * halfZ);

                float nearest = 10f;
                foreach (Vector3 avoid in avoidPoints)
                {
                    float distance = Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(avoid.x, avoid.z));
                    if (distance < nearest) nearest = distance;
                }

                if (nearest > bestScore)
                {
                    bestScore = nearest;
                    best = candidate;
                }
            }

            position = new Vector3(best.x, bounds.max.y, best.z);

            Vector3 facing = new Vector3(center.x - best.x, 0f, center.z - best.z);
            if (facing.sqrMagnitude < 0.01f)
            {
                facing = transform.forward;
                facing.y = 0f;
            }
            rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
        }

        private GameObject CreateKioskPart(Transform parent,
            PrimitiveType type, string partName, Vector3 localPosition, Vector3 localScale, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            // 키오스크가 손님이나 플레이어의 이동을 막지 않게 충돌체를 제거합니다.
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            Renderer partRenderer = part.GetComponent<Renderer>();
            if (partRenderer != null) partRenderer.material.color = color;
            return part;
        }

        /// <summary>키오스크 주문용: 플레이어 거리와 상관없이 주문을 요청합니다.</summary>
        public void AutoRequestOrder()
        {
            OrderRequested = true;

            if (orderCanvasObject != null)
            {
                orderCanvasObject.SetActive(false);
            }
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
        /// 1층 식당에 이미 배치된 실제 접시의 중심과 윗면을 음식 위치로 사용합니다.
        /// 좌석 인덱스마다 가장 가까운 접시를 연결해 손님 앞 접시에 음식이 놓입니다.
        /// </summary>
        private void AlignFoodPointsToScenePlates()
        {
            if (seats.Count == 0) return;

            Transform root = transform.Find("FoodPoints");
            if (root == null)
            {
                GameObject rootObject = new GameObject("FoodPoints");
                root = rootObject.transform;
                root.SetParent(transform, false);
            }

            List<Transform> plateRoots = GetScenePlateRoots();
            float expectedY = foodPoints.Count > 0
                ? foodPoints[0].position.y
                : transform.position.y + 0.9f;
            List<Transform> nearbyPlates = plateRoots
                .FindAll(plate => plate != null &&
                    HorizontalDistance(plate.position, transform.position) <= 2.25f &&
                    Mathf.Abs(GetPlateTop(plate) - expectedY) <= 0.5f);
            if (nearbyPlates.Count == 0) return;

            int desiredCount = Mathf.Min(seats.Count, nearbyPlates.Count);
            while (root.childCount < desiredCount)
            {
                GameObject pointObject = new GameObject($"FoodPoint_{root.childCount:00}");
                pointObject.transform.SetParent(root, false);
            }

            foodPoints.Clear();
            HashSet<Transform> used = new HashSet<Transform>();
            for (int i = 0; i < desiredCount; i++)
            {
                Transform point = root.GetChild(i);
                Transform seat = seats[i];
                Transform plate = nearbyPlates
                    .FindAll(candidate => !used.Contains(candidate))
                    .OrderBy(candidate => HorizontalDistance(candidate.position, seat.position))
                    .FirstOrDefault();
                if (plate == null) break;

                used.Add(plate);
                Bounds bounds = GetPlateBounds(plate);
                point.name = $"FoodPoint_{i:00}";
                point.position = new Vector3(
                    bounds.center.x, bounds.max.y + 0.009f, bounds.center.z);

                Vector3 towardCenter = transform.position - point.position;
                towardCenter.y = 0f;
                if (towardCenter.sqrMagnitude > 0.001f)
                    point.rotation = Quaternion.LookRotation(
                        towardCenter.normalized, Vector3.up);
                foodPoints.Add(point);
            }
        }

        private List<Transform> GetScenePlateRoots()
        {
            int sceneHandle = gameObject.scene.handle;
            if (cachedPlateSceneHandle == sceneHandle && cachedPlateRoots.Count > 0)
                return cachedPlateRoots;

            cachedPlateSceneHandle = sceneHandle;
            cachedPlateRoots.Clear();
            HashSet<Transform> uniquePlates = new HashSet<Transform>();
            foreach (Renderer renderer in FindObjectsByType<Renderer>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                Transform current = renderer.transform;
                while (current != null)
                {
                    if (current.name.StartsWith("SM_Plate_",
                            System.StringComparison.OrdinalIgnoreCase) ||
                        (current.name.StartsWith("Set",
                            System.StringComparison.OrdinalIgnoreCase) &&
                         current.name.Contains("_Plate_")))
                    {
                        if (current.gameObject.scene == gameObject.scene &&
                            uniquePlates.Add(current))
                            cachedPlateRoots.Add(current);
                        break;
                    }
                    current = current.parent;
                }
            }
            return cachedPlateRoots;
        }

        private static Bounds GetPlateBounds(Transform plate)
        {
            Renderer[] renderers = plate.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0
                ? renderers[0].bounds
                : new Bounds(plate.position, Vector3.zero);
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static float GetPlateTop(Transform plate)
        {
            return GetPlateBounds(plate).max.y;
        }

        private static float HorizontalDistance(Vector3 left, Vector3 right)
        {
            left.y = 0f;
            right.y = 0f;
            return Vector3.Distance(left, right);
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
                    Vector3.up * Placement.seatHeightOffset;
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

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform oldSeat = root.GetChild(i);
                if (oldSeat.name.StartsWith("Seat_"))
                {
                    Destroy(oldSeat.gameObject);
                }
            }

            CreateSeatPointsFromNearbyChairs(root);

            // 실제 의자가 없는 테이블에는 좌표만 존재하는 가상 좌석을 만들지 않습니다.
            // 따라서 손님이 의자가 아닌 허공에 앉을 수 없습니다.
        }

        /// <summary>
        /// 이 테이블의 직계 자식 중 이름에 "Chair"가 들어간 오브젝트를 좌석으로 사용합니다.
        /// (예: Table_1 아래의 Set07_Chair_01/02/03) 하이러라키 소속이 곧 좌석 배정 기준이라
        /// 이름 목록이나 거리 추정 같은 별도 매핑이 필요 없습니다.
        /// </summary>
        private void CreateSeatPointsFromNearbyChairs(Transform root)
        {
            List<Transform> nearbyChairs = new List<Transform>();

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform candidate = transform.GetChild(i);
                if (candidate == null || candidate == root) continue;

                string candidateName = candidate.name;
                if (!candidateName.Contains("Chair") ||
                    candidateName.Contains("SeatPoint"))
                {
                    continue;
                }

                nearbyChairs.Add(candidate);
            }

            // Set 번호 안에서 의자 번호 순으로 안정적인 좌석 순서를 만듭니다.
            nearbyChairs.Sort((left, right) =>
                string.CompareOrdinal(left.name, right.name));

            int chairCount = nearbyChairs.Count;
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
                    Vector3.up * Placement.seatHeightOffset;
                seat.rotation = Quaternion.LookRotation(towardTable);
                ChairSeatAnchor anchor = seatObject.AddComponent<ChairSeatAnchor>();
                anchor.chair = chair;
                anchor.chairRestPosition = chair.position;
                seats.Add(seat);
            }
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
