using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NodeSystem;

namespace Simulation
{
    /// <summary>
    /// 블록 그래프에서 전달된 명령을 순서대로 실행하는
    /// 레스토랑 VR 시뮬레이션의 핵심 실행 클래스
    ///
    /// 주요 기능
    /// - 시뮬레이션 환경 초기화
    /// - 손님, 테이블, 주방 및 음식 상태 관리
    /// - 블록 명령 순차 실행
    /// - 대화와 상호작용 상태 관리
    ///
    /// 기능별 코드는 partial 클래스로 분리되어 있음
    /// </summary>
    public partial class SimulationRunner : MonoBehaviour
    {
        [Header("새 환경 프리팹")]
        public GameObject environmentPrefab;

        private GameObject currentEnvironment;

        [Header("설정")]
        public GameObject guestPrefab;
        public GameObject maleGuestPrefab;
        public GameObject femaleGuestPrefab;

        [Header("손님 크기")]
        [Tooltip("식당 가구 비율에 맞춰 생성된 모든 손님의 원본 크기에 곱했음.")]
        [Range(0.8f, 1.5f)]
        public float guestScaleMultiplier = 1f;

        [Header("Pop System Pro 성별 캐릭터 목록")]
        [Tooltip("Man_ 프리팹 전체 목록에서 손님마다 무작위로 선택했음.")]
        public GameObject[] maleGuestPrefabs;
        [Tooltip("Girl_ 프리팹 전체 목록에서 손님마다 무작위로 선택했음.")]
        public GameObject[] femaleGuestPrefabs;

        [Header("손님 착석 애니메이션")]
        [Tooltip("MoCapCentral의 서 있는 자세에서 테이블 의자로 앉는 Animator Controller")]
        public RuntimeAnimatorController seatedGuestController;

        public GameObject kitchenCounterPrefab;
        public GameObject tablePrefab;
        public GameObject chickenPrefab;

        [Header("메뉴 음식 프리팹")]
        public GameObject burgerFoodPrefab;
        public GameObject beefDishFoodPrefab;
        public GameObject chickenDishFoodPrefab;
        public GameObject fishDishFoodPrefab;
        public GameObject octopusDishFoodPrefab;

        [Header("위치 직접 지정")]
        public Transform guestSpawnPoint;
        public Transform kitchenUIPoint;

        [Header("주방 UI 세부 위치")]
        public Vector3 kitchenSignLocalPosition = new Vector3(0f, 0.35f, 0f);
        public Vector3 cookingUILocalPosition = new Vector3(0f, -0.15f, 0f);

        [Header("음식 생성 높이")]
        [Tooltip("조리대 표면을 기준으로 한 음식 바닥 높이입니다.")]
        public float foodSpawnHeightOffset = -0.18f;

        [Header("시뮬레이션 UI 글꼴")]
        [Tooltip("메인 메뉴와 동일한 HiKR ExtraBold TMP 폰트")]
        public TMP_FontAsset simulationUIFont;

        private int nextTMPUIRefreshFrame;

        private List<TestGuest> currentTeamGuests = new List<TestGuest>();
        private List<TestGuest> activeGuests = new List<TestGuest>();

        private Dictionary<int, GameObject> tables =
            new Dictionary<int, GameObject>();

        private Dictionary<int, int> tableOccupancies =
            new Dictionary<int, int>();

        private Dictionary<int, RestaurantTable> restaurantTables =
            new Dictionary<int, RestaurantTable>();

        private List<List<TestGuest>> guestTeams =
            new List<List<TestGuest>>();

        /// <summary>성별 목록 안에서 캐릭터 프리팹 하나를 무작위로 선택했음.</summary>
        private GameObject GetRandomGuestPrefab(bool isFemale)
        {
            GameObject[] candidates = isFemale
                ? femaleGuestPrefabs
                : maleGuestPrefabs;

            if (candidates != null && candidates.Length > 0)
            {
                int startIndex = Random.Range(0, candidates.Length);
                for (int offset = 0; offset < candidates.Length; offset++)
                {
                    GameObject candidate = candidates[(startIndex + offset) % candidates.Length];
                    if (candidate != null)
                    {
                        return candidate;
                    }
                }
            }

            return isFemale ? femaleGuestPrefab : maleGuestPrefab;
        }

        /// <summary>손님 위치 아래의 Floor/Ground 콜라이더를 찾아 실제 바닥 표면 높이를 계산했음.</summary>
        private float GetRestaurantFloorHeight(Vector3 position)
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
                string objectName = hit.collider.gameObject.name;
                if (objectName.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    objectName.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (hit.point.y > bestFloorY)
                {
                    bestFloorY = hit.point.y;
                }
            }

            if (!float.IsNegativeInfinity(bestFloorY))
            {
                return bestFloorY;
            }

            GameObject floor = GameObject.Find("Floor");
            if (floor != null)
            {
                Collider floorCollider = floor.GetComponent<Collider>();
                if (floorCollider != null) return floorCollider.bounds.max.y;
                Renderer floorRenderer = floor.GetComponent<Renderer>();
                if (floorRenderer != null) return floorRenderer.bounds.max.y;
            }

            return 0f;
        }


        private Dictionary<int, TableOrderData> tableOrders =
            new Dictionary<int, TableOrderData>();

        private int expectedTableOrderCount;
        private int initialConfiguredGuestCount;
        private bool arrivalSequenceCompleted = true;
        private int heldTableOrderId = -1;
        private float tableEatingDuration = 5f;

        private Text subtitleText;
        private Text guestSubtitleText;
        private GameObject guestCanvasObj;

        public bool isDialogueTouched = false;

        private int selectedFoodCount = 1;
        private bool isFirstFood = true;
        private bool hasOrderedFood = false;

        private GameObject kitchenCounter;
        private Transform foodSpawnPoint;
        private GameObject heldFoodObj;

        private bool isHoldingFood = false;
        private bool isFoodServed = false;

        private GameObject cookingCanvasObj;
        private Image loadingFill;
        private GameObject bringFoodBtnObj;
        private bool isBringFoodClicked = false;

        // PopulationGuest에서 생성되는 손님의 고유 번호
        private int populationGuestSequence = 0;

        /// <summary>
        /// 매 프레임 손님 대화 UI가 카메라를 바라보도록 조정하고,
        /// 음식을 들고 있는 동안 테이블 서빙 입력을 처리
        /// </summary>
        private void Update()
        {
            RefreshSimulationTMPUI();
            UpdateGuestCanvasRotation();
            UpdateReadyFoodPickupInput();
            UpdateHeldFoodTableContact();
            UpdateFoodServingInput();
            UpdateTableOrderPanels();
            UpdateSimulationDashboard();
            UpdateComplaintSystem();
        }

        /// <summary>
        /// 실행 중 생성되는 자막, 주문, 조리, 테이블 UI까지 메인 메뉴 TMP 폰트로 통일했음.
        /// </summary>
        private void RefreshSimulationTMPUI()
        {
            if (Time.frameCount < nextTMPUIRefreshFrame) return;
            // 새로 생긴 주문·대시보드 UI가 육안에 보이기 전에 TMP 폰트를 적용했음.
            // XR 시스템 Canvas는 아래에서 제외하므로 짧은 간격으로 확인해도 입력에 간섭하지 않음.
            nextTMPUIRefreshFrame = Time.frameCount + 1;

            TMPUIRuntimeConverter.ConfigureFont(simulationUIFont);
            foreach (Canvas canvas in FindObjectsByType<Canvas>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string canvasName = canvas.gameObject.name;
                bool simulationCanvas =
                    canvasName.Contains("Subtitle") ||
                    canvasName.Contains("Cooking") ||
                    canvasName.Contains("OrderBubble") ||
                    canvasName.Contains("Complaint") ||
                    canvasName.Contains("FoodPickup") ||
                    canvasName.Contains("SimulationDashboard") ||
                    canvasName.Contains("TableStatus") ||
                    canvas.GetComponentInParent<ComplaintBubble>(true) != null;

                // XR 입력과 이동을 담당하는 시스템 Canvas는 건드리지 않았음.
                if (!simulationCanvas) continue;
                TMPUIRuntimeConverter.InstallOn(canvas);
            }
        }
    }
}
