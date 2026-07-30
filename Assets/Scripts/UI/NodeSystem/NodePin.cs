using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

/// <summary>
/// 노드의 입력(Input) 핀과 출력(Output) 핀을 관리하는 클래스
///
/// 주요 기능
/// - 출력 핀에서 연결선 생성 시작
/// - 드래그 중 임시 연결선 갱신
/// - 입력 핀에 연결 완료
/// - 연결 취소 처리
/// - 블록 이동 시 연결선 위치 갱신
/// </summary>
/// 
namespace NodeSystem
{
    public class NodePin : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        public enum PinType { Input, Output }
        
        public PinType pinType;
        public BlockNode parentNode;
        public RectTransform rectTransform;

        public List<ConnectionLine> connections = new List<ConnectionLine>();

        /// <summary>
        /// RectTransform이 연결되지 않은 경우
        /// 현재 오브젝트의 RectTransform을 자동으로 연결
        /// </summary>
        private void Awake()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        }

        /// <summary>
        /// 출력 핀에서 드래그가 시작되면
        /// 새로운 연결선 생성을 시작
        /// </summary>
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (pinType == PinType.Output)
            {
                NodeWorkspaceManager.Instance.StartConnection(this);
            }
        }

        /// <summary>
        /// 드래그 중 마우스 위치에 맞춰
        /// 임시 연결선을 갱신
        /// </summary>
        public void OnDrag(PointerEventData eventData)
        {
            if (pinType == PinType.Output)
            {
                NodeWorkspaceManager.Instance.UpdateTempConnection(eventData);
            }
        }

        /// <summary>
        /// 드래그가 종료되었을 때
        /// 연결이 완료되지 않은 경우 임시 연결선을 제거
        /// </summary>
        public void OnEndDrag(PointerEventData eventData)
        {
            // OnDrop이 선행된 뒤 호출됨
            if (pinType == PinType.Output)
            {
                // 매니저에서 템프 라인이 남아있다면 제대로 된 대상에 Drop되지 않은 것이므로 취소 처리
                NodeWorkspaceManager.Instance.CancelConnection(); 
            }
        }

        /// <summary>
        /// 입력 핀 위에서 드롭되면
        /// 출력 핀과 입력 핀을 연결
        /// </summary>
        public void OnDrop(PointerEventData eventData)
        {
            // 마우스를 클릭 해제하는 지점에 이 Input Pin이 있을 경우 트리거
            if (pinType == PinType.Input)
            {
                NodeWorkspaceManager.Instance.FinishConnection(this);
            }
        }


        /// <summary>
        /// 이 핀에 연결된 모든 연결선의 위치를 갱신하고
        /// 삭제된 연결선 정보를 정리
        /// </summary>
        public void UpdateLinePositions()
        {
            foreach (var line in connections)
            {
                if (line != null)
                {
                    line.UpdateLinePosition();
                }
            }
            
            // 삭제된 연결선 Null 레퍼런스 정리
            connections.RemoveAll(item => item == null);
        }
    }
}
