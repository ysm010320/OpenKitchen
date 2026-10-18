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

        [Header("손님 배치 / 착석 튜닝")]
        [Tooltip("Play 중 인스펙터에서 값을 바꾸면 이후 생성·이동·착석 손님에 반영됩니다.")]
        public GuestPlacementSettings guestPlacement = new GuestPlacementSettings();

        [Header("Pop System Pro 성별 캐릭터 목록")]
        [Tooltip("Man_ 프리팹 전체 목록에서 손님마다 무작위로 선택했음.")]
        public GameObject[] maleGuestPrefabs;
        [Tooltip("Girl_ 프리팹 전체 목록에서 손님마다 무작위로 선택했음.")]
        public GameObject[] femaleGuestPrefabs;

        [Header("손님 착석 애니메이션")]
        [Tooltip("MoCapCentral의 서 있는 자세에서 테이블 의자로 앉는 Animator Controller")]
        public RuntimeAnimatorController seatedGuestController;
        public RuntimeAnimatorController eatingGuestController;

        public GameObject kitchenCounterPrefab;
        public GameObject tablePrefab;

        [Header("메뉴 음식 프리팹")]
        public GameObject burgerFoodPrefab;
        public GameObject beefDishFoodPrefab;
        public GameObject chickenDishFoodPrefab;
        public GameObject fishDishFoodPrefab;
        public GameObject octopusDishFoodPrefab;
        public GameObject basicChickenFoodPrefab;
        // 위 프리팹들(SM_XXXDish_URP 등)은 접시가 포함되어 있지 않은 요리
        // 메시라서, 손으로 집을 때 이 접시를 아래에 깔아 붙입니다.
        public GameObject readyPlatePrefab;

        [Header("위치 직접 지정")]
        public Transform guestSpawnPoint;
        public Transform kitchenUIPoint;

        [Header("손님 대사 UI 튜닝")]
        [Tooltip("손님 머리 위 대사창의 손님 기준 높이(Y)입니다.")]
        public float guestSubtitleLocalHeight = 1.5f;
        [Tooltip("손님 대사창 글자 크기입니다.")]
        public int guestSubtitleFontSize = 32;

        [Header("직원 대사 UI 튜닝")]
        [Tooltip("직원(주방장) 대사창의 카메라 기준 높이(Y)입니다. 음수면 시야보다 아래에 표시됩니다.")]
        public float staffSubtitleLocalHeight = -0.5f;

        [Header("발소리 튜닝")]
        [Tooltip("손님 한 걸음마다의 이동 거리(m)입니다. 작을수록 발소리가 자주 납니다.")]
        public float footstepStrideLength = 1.4f;

        [Header("주방 UI 세부 위치")]
        public Vector3 kitchenSignLocalPosition = new Vector3(0f, 0.35f, 0f);
        public Vector3 cookingUILocalPosition = new Vector3(0f, -0.15f, 0f);

        [Header("음식 생성 높이")]
        [InspectorName("음식 높이 오프셋 (m)")]
        [Tooltip("조리대 표면 기준 음식 바닥의 높이입니다. 양수는 위로, 음수는 아래로 이동합니다.")]
        public float foodSpawnHeightOffset = 0f;

        [Header("주방 음식 생성 범위 (월드 좌표)")]
        [InspectorName("X 최소")]
        public float kitchenFoodSpawnMinX = 0.327f;
        [InspectorName("X 최대")]
        public float kitchenFoodSpawnMaxX = 0.464f;
        [InspectorName("고정 Y")]
        public float kitchenFoodSpawnY = 0.812f;
        [InspectorName("고정 Z")]
        public float kitchenFoodSpawnZ = -1.236f;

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

        /// <summary>손님 위치 아래 식당 타일/바닥 메시를 기준으로 실제 바닥 높이를 계산했음.</summary>
        private float GetRestaurantFloorHeight(Vector3 position)
        {
            GuestPlacementSettings settings =
                guestPlacement ?? GuestPlacementSettings.Default;
            return RestaurantFloorUtility.ResolveFloorHeight(
                position,
                settings,
                settings.floorSamplePadding
            );
        }

        /// <summary>생성된 손님에 현재 인스펙터 튜닝 값을 연결했음.</summary>
        public void ConfigureGuest(TestGuest guest)
        {
            if (guest == null) return;

            GuestPlacementSettings settings =
                guestPlacement ?? GuestPlacementSettings.Default;

            guest.ConfigurePlacement(settings);
            guest.ApplyRestaurantScale(settings.scaleMultiplier);
            guest.ConfigureSeatedAnimation(seatedGuestController);
            guest.ConfigureEatingAnimation(eatingGuestController);
            guest.footstepStrideLength = footstepStrideLength;
        }

        /// <summary>테이블 좌석 포인트에 현재 인스펙터 튜닝 값을 반영했음.</summary>
        public void ApplyGuestPlacementToTables()
        {
            GuestPlacementSettings settings =
                guestPlacement ?? GuestPlacementSettings.Default;

            foreach (RestaurantTable table in restaurantTables.Values)
            {
                if (table != null)
                {
                    table.ApplyPlacementSettings(settings);
                }
            }
        }


        private Dictionary<int, TableOrderData> tableOrders =
            new Dictionary<int, TableOrderData>();

        private int expectedTableOrderCount;
        private int initialConfiguredGuestCount;
        private bool arrivalSequenceCompleted = true;
        private float tableEatingDuration = 5f;

        /// <summary>한쪽 손이 현재 나르고 있는 음식 상태입니다. 양손이 각각 하나씩 들 수 있습니다.</summary>
        private sealed class HeldFoodSlot
        {
            public int orderTableId = -1;
            public FoodOrderUnit unit;
            public GameObject foodObj;
            public bool isHolding;
            public bool isServed;
        }

        private readonly HeldFoodSlot rightHandFood = new HeldFoodSlot();
        private readonly HeldFoodSlot leftHandFood = new HeldFoodSlot();

        private Text subtitleText;
        private Text guestSubtitleText;
        private GameObject guestCanvasObj;

        public bool isDialogueTouched = false;

        private int selectedFoodCount = 1;
        private bool isFirstFood = true;
        private bool hasOrderedFood = false;

        private GameObject kitchenCounter;
        private Transform foodSpawnPoint;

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
            UpdateServingTray();
            UpdateFoodServingInput();
            UpdateTableOrderPanels();
            UpdateSimulationDashboard();
            UpdateRevenueDashboard();
            UpdateComplaintSystem();
            UpdateEarlyStopInput();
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
                    canvasName.Contains("HudToggle") ||
                    canvasName.Contains("SimulationDashboard") ||
                    canvasName.Contains("RevenueDashboard") ||
                    canvasName.Contains("TableStatus") ||
                    canvas.GetComponentInParent<ComplaintBubble>(true) != null;

                // XR 입력과 이동을 담당하는 시스템 Canvas는 건드리지 않았음.
                if (!simulationCanvas) continue;
                TMPUIRuntimeConverter.InstallOn(canvas);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!Application.isPlaying || restaurantTables == null)
            {
                return;
            }

            ApplyGuestPlacementToTables();

            foreach (TestGuest guest in activeGuests)
            {
                if (guest != null)
                {
                    guest.ConfigurePlacement(
                        guestPlacement ?? GuestPlacementSettings.Default
                    );
                }
            }
        }
#endif
    }
}
