using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;

namespace NodeSystem
{
    /// <summary>
    /// 노드 작업 공간 전체를 관리하는 핵심 클래스입니다.
    ///
    /// 기능별 코드는 partial 파일로 분리되어 있습니다.
    /// - 노드 생성: NodeWorkspaceManager.Nodes.cs
    /// - 연결선: NodeWorkspaceManager.Connections.cs
    /// - UI 버튼: NodeWorkspaceManager.UI.cs
    /// - 저장 및 불러오기: NodeWorkspaceManager.SaveLoad.cs
    /// </summary>
    public partial class NodeWorkspaceManager :
        MonoBehaviour
    {
        public static NodeWorkspaceManager Instance
        {
            get;
            private set;
        }

        /// <summary>
        /// 다음에 생성할 블록에 부여할 고유 번호입니다.
        /// </summary>
        private int nextBlockId = 1;

        [Header("노드 및 연결선 레이어")]
        public RectTransform nodeLayer;
        public RectTransform lineLayer;

        [Header("블록 프리팹")]
        [Tooltip("일반 블록을 생성할 때 사용하는 프리팹")]
        public GameObject blockPrefab;

        [Tooltip("PopulationGuest 전용 블록 프리팹")]
        public GameObject populationGuestBlockPrefab;

        [Tooltip("FoodComplaint 전용 블록 프리팹")]
        public GameObject foodComplaintBlockPrefab;

        [Tooltip("노드 사이의 연결선을 표시하는 프리팹")]
        public GameObject connectionLinePrefab;

        [Header("블록 에디터 글꼴")]
        [Tooltip("메인 메뉴와 동일한 HiKR ExtraBold TMP 폰트")]
        public TMP_FontAsset blockEditorFont;

        [Header("현재 연결 상태")]
        private NodePin currentDraggingPin;
        private ConnectionLine tempLine;
        private RectTransform trashZoneRect;

        [Header("블록 휴지통 이미지")]
        [SerializeField] private Sprite trashClosedSprite;
        [SerializeField] private Sprite trashOpenSprite;
        private Image trashZoneImage;

        public bool IsPointerOverTrash(Vector2 screenPosition, Camera eventCamera)
        {
            return trashZoneRect != null && trashZoneRect.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(trashZoneRect, screenPosition, eventCamera);
        }

        public void UpdateTrashVisual(Vector2 screenPosition, Camera eventCamera)
        {
            if (trashZoneImage == null) return;
            trashZoneImage.sprite = IsPointerOverTrash(screenPosition, eventCamera)
                ? trashOpenSprite
                : trashClosedSprite;
        }

        public void ResetTrashVisual()
        {
            if (trashZoneImage != null)
            {
                trashZoneImage.sprite = trashClosedSprite;
            }
        }

        /// <summary>
        /// 싱글턴을 설정하고 블록 생성 버튼과 실행 버튼을 만든 후,
        /// PlayerPrefs에 저장된 그래프가 있으면 불러옵니다.
        /// </summary>
        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            RepairUIInputForMouseAndTouch();
            CreateInGameRunButton();
            CreateFoodButtons();
            CreateTrashZone();
            LoadGraph();

            // 블록 에디터의 기존 글자와 이후 생성되는 글자를 TMP 화면 출력으로 통일했음.
            TMPUIRuntimeConverter.ConfigureFont(blockEditorFont);
            foreach (Canvas canvas in FindObjectsByType<Canvas>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                TMPUIRuntimeConverter.InstallOn(canvas);
            }
        }

        /// <summary>마우스와 터치가 Button, TMP UI, 블록 핀에 전달되도록 복구합니다.</summary>
        private void RepairUIInputForMouseAndTouch()
        {
            Canvas editorCanvas = GetComponentInParent<Canvas>(true);
            if (editorCanvas != null && editorCanvas.transform.localScale.sqrMagnitude < 0.01f)
            {
                editorCanvas.transform.localScale = Vector3.one;
            }

            EventSystem eventSystem = FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject eventObject = new GameObject("EventSystem_Auto");
                eventSystem = eventObject.AddComponent<EventSystem>();
            }
            eventSystem.enabled = true;

            InputSystemUIInputModule inputModule =
                eventSystem.GetComponent<InputSystemUIInputModule>();
            if (inputModule == null)
            {
                inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            inputModule.UnassignActions();
            inputModule.actionsAsset = null;
            inputModule.AssignDefaultActions();
            inputModule.enabled = true;

            Image workspaceImage = GetComponent<Image>();
            if (workspaceImage != null)
            {
                workspaceImage.raycastTarget = true;
            }

            foreach (Canvas canvas in FindObjectsByType<Canvas>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None))
            {
                GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
                if (raycaster == null)
                {
                    raycaster = canvas.gameObject.AddComponent<GraphicRaycaster>();
                }
                raycaster.enabled = true;
            }

            Debug.Log("[UI 터치 테스트] EventSystem / 마우스 / 터치 입력 복구 완료");
        }

        /// <summary>
        /// 이 매니저가 제거될 때 싱글턴 참조를 정리합니다.
        /// </summary>
        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
