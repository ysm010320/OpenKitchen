using UnityEngine;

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

        [Header("현재 연결 상태")]
        private NodePin currentDraggingPin;
        private ConnectionLine tempLine;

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

            CreateInGameRunButton();
            CreateFoodButtons();
            LoadGraph();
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
