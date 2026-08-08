using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NodeSystem
{
    /// <summary>
    /// 블록 에디터에서 하나의 블록 노드를 관리하는 핵심 클래스입니다.
    /// 블록 정보, 입력·출력 핀, 입력 UI, 드래그 이동 및 연결선 갱신 기능을 여러 partial 파일로 나누어 관리합니다.
    /// </summary>
    public partial class BlockNode :
        MonoBehaviour,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        [Header("블록 정보")]
        public int blockId;
        public string blockName;
        public string blockType;

        [Header("UI Elements")]
        public RectTransform rectTransform;
        public InputField parameterInput;
        public InputField parameterInput2;
        public List<InputField> menuSlotInputs = new List<InputField>();
        public List<Dropdown> menuSlotDropdowns = new List<Dropdown>();

        [Header("Pins")]
        public List<NodePin> inputPins =
            new List<NodePin>();

        public List<NodePin> outputPins =
            new List<NodePin>();

        private Vector2 dragOffset;
        private bool isDraggingBlock;

        /// <summary>
        /// 블록이 생성될 때 필요한 RectTransform과 입력 UI를 연결하고,
        /// 현재 블록 타입에 맞는 입력창 표시 상태를 복구합니다.
        /// </summary>
        private void Awake()
        {
            if (rectTransform == null)
            {
                rectTransform =
                    GetComponent<RectTransform>();
            }

            if (blockType != "PopulationGuest")
            {
                ConnectOrCreateParameterInput();
                ConnectExistingSecondInput();
            }

            UpdateInputFieldVisibility();
            if (!string.IsNullOrEmpty(blockType))
            {
                UpdateBlockTitle(blockType);
            }
            ApplyComplaintBlockVisualStyle();
        }
    }
}
