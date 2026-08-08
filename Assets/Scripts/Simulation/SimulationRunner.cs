using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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
            UpdateGuestCanvasRotation();
            UpdateReadyFoodPickupInput();
            UpdateHeldFoodTableContact();
            UpdateFoodServingInput();
            UpdateTableOrderPanels();
            UpdateSimulationDashboard();
            UpdateComplaintSystem();
        }
    }
}
