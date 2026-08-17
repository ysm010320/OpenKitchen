using UnityEngine;
using UnityEngine.EventSystems;

namespace NodeSystem
{
    /// <summary>
    /// 출력 핀에서 입력 핀으로 이어지는 노드 연결을 관리합니다.
    ///
    /// 주요 기능:
    /// - 연결 시작
    /// - 임시 연결선 갱신
    /// - 연결 성공 여부 검사
    /// - 연결 결과 로그 출력
    /// - 잘못된 연결 취소
    /// </summary>
    public partial class NodeWorkspaceManager
    {
        public void DisconnectLine(ConnectionLine line)
        {
            if (line == null) return;
            if (line.startPin != null) line.startPin.connections.Remove(line);
            if (line.endPin != null) line.endPin.connections.Remove(line);
            Destroy(line.gameObject);
            Debug.Log("[노드 연결] 오른쪽 클릭으로 연결을 해제했음.");
        }

        public void DeleteNode(BlockNode node)
        {
            if (node == null) return;
            System.Collections.Generic.HashSet<ConnectionLine> lines =
                new System.Collections.Generic.HashSet<ConnectionLine>();

            foreach (NodePin pin in node.inputPins)
                if (pin != null) foreach (ConnectionLine line in pin.connections) if (line != null) lines.Add(line);
            foreach (NodePin pin in node.outputPins)
                if (pin != null) foreach (ConnectionLine line in pin.connections) if (line != null) lines.Add(line);

            foreach (ConnectionLine line in lines) DisconnectLine(line);
            Destroy(node.gameObject);
            Debug.Log($"[블록 삭제] {node.blockType} 블록을 휴지통으로 삭제했음.");
        }
        /// <summary>
        /// 출력 핀에서 연결 드래그를 시작합니다.
        /// 시작한 블록과 핀 정보를 Console에 출력합니다.
        /// </summary>
        public void StartConnection(
            NodePin startPin
        )
        {
            if (startPin == null)
            {
                Debug.LogError(
                    "[노드 연결 실패] " +
                    "StartPin이 null입니다."
                );
                return;
            }

            if (
                startPin.pinType ==
                NodePin.PinType.Input
            )
            {
                Debug.LogWarning(
                    "[노드 연결 시작 취소] " +
                    "입력 핀에서는 연결을 시작할 수 없습니다."
                );
                return;
            }

            if (startPin.parentNode == null)
            {
                Debug.LogError(
                    "[노드 연결 실패] " +
                    $"{startPin.name}의 Parent Node가 " +
                    "연결되지 않았습니다."
                );
                return;
            }

            if (
                connectionLinePrefab == null ||
                lineLayer == null
            )
            {
                Debug.LogError(
                    "[노드 연결 실패] " +
                    "Connection Line Prefab 또는 " +
                    "Line Layer가 연결되지 않았습니다."
                );
                return;
            }

            // 이전 임시 연결선이 남아 있다면 제거합니다.
            CancelConnection(false);

            currentDraggingPin = startPin;

            GameObject lineObject =
                Instantiate(
                    connectionLinePrefab,
                    lineLayer
                );

            tempLine =
                lineObject.GetComponent<ConnectionLine>();

            if (tempLine == null)
            {
                Debug.LogError(
                    "[노드 연결 실패] " +
                    "ConnectionLine 프리팹에 " +
                    "ConnectionLine 컴포넌트가 없습니다."
                );

                Destroy(lineObject);
                currentDraggingPin = null;
                return;
            }

            tempLine.startPin = startPin;

            Debug.Log(
                "[노드 연결 시작]\n" +
                $"시작 블록: {GetNodeDescription(startPin.parentNode)}\n" +
                $"출력 핀: {startPin.name}"
            );
        }

        /// <summary>
        /// 출력 핀을 드래그하는 동안 임시 연결선을
        /// 현재 포인터 위치까지 갱신합니다.
        /// 매 프레임 호출되므로 별도 로그는 출력하지 않습니다.
        /// </summary>
        public void UpdateTempConnection(
            PointerEventData eventData
        )
        {
            if (
                tempLine == null ||
                lineLayer == null ||
                eventData == null
            )
            {
                return;
            }

            bool converted =
                RectTransformUtility
                    .ScreenPointToLocalPointInRectangle(
                        lineLayer,
                        eventData.position,
                        eventData.pressEventCamera,
                        out Vector2 localPoint
                    );

            if (!converted)
            {
                return;
            }

            tempLine.UpdateTempLinePosition(
                localPoint
            );
        }

        /// <summary>
        /// 입력 핀에 드롭했을 때 연결 조건을 검사하고,
        /// 성공하면 양쪽 핀의 Connections 목록에 연결선을 등록합니다.
        /// </summary>
        public void FinishConnection(
            NodePin dropTargetPin
        )
        {
            if (
                tempLine == null ||
                currentDraggingPin == null
            )
            {
                Debug.LogWarning(
                    "[노드 연결 완료 실패] " +
                    "현재 생성 중인 임시 연결선이 없습니다."
                );
                return;
            }

            if (dropTargetPin == null)
            {
                Debug.LogWarning(
                    "[노드 연결 실패] " +
                    "드롭 대상 핀이 null입니다."
                );

                CancelConnection();
                return;
            }

            if (
                dropTargetPin.pinType !=
                NodePin.PinType.Input
            )
            {
                Debug.LogWarning(
                    "[노드 연결 실패] " +
                    $"{dropTargetPin.name}은 입력 핀이 아닙니다."
                );

                CancelConnection();
                return;
            }

            if (dropTargetPin.parentNode == null)
            {
                Debug.LogError(
                    "[노드 연결 실패] " +
                    $"{dropTargetPin.name}의 Parent Node가 " +
                    "연결되지 않았습니다."
                );

                CancelConnection();
                return;
            }

            if (
                currentDraggingPin.parentNode ==
                dropTargetPin.parentNode
            )
            {
                Debug.LogWarning(
                    "[노드 연결 실패] " +
                    "같은 블록의 입력 핀과 출력 핀은 " +
                    "연결할 수 없습니다."
                );

                CancelConnection();
                return;
            }

            // 같은 두 핀이 이미 연결되어 있는지 확인합니다.
            if (
                IsAlreadyConnected(
                    currentDraggingPin,
                    dropTargetPin
                )
            )
            {
                Debug.LogWarning(
                    "[노드 연결 실패] " +
                    "두 핀은 이미 연결되어 있습니다."
                );

                CancelConnection();
                return;
            }

            NodePin startPin =
                currentDraggingPin;

            tempLine.endPin =
                dropTargetPin;

            tempLine.UpdateLinePosition();

            if (
                !startPin.connections.Contains(
                    tempLine
                )
            )
            {
                startPin.connections.Add(
                    tempLine
                );
            }

            if (
                !dropTargetPin.connections.Contains(
                    tempLine
                )
            )
            {
                dropTargetPin.connections.Add(
                    tempLine
                );
            }

            ConnectionLine completedLine =
                tempLine;

            completedLine.EnableRightClick();

            tempLine = null;
            currentDraggingPin = null;

            Debug.Log(
                "[노드 연결 성공]\n" +
                $"시작 블록: {GetNodeDescription(startPin.parentNode)}\n" +
                $"출력 핀: {startPin.name}\n" +
                $"도착 블록: {GetNodeDescription(dropTargetPin.parentNode)}\n" +
                $"입력 핀: {dropTargetPin.name}\n" +
                $"시작 핀 연결 수: {startPin.connections.Count}\n" +
                $"도착 핀 연결 수: {dropTargetPin.connections.Count}\n" +
                $"연결선: {completedLine.name}"
            );
        }

        /// <summary>
        /// 두 핀이 이미 같은 연결선으로 연결되어 있는지 확인합니다.
        /// </summary>
        private bool IsAlreadyConnected(
            NodePin startPin,
            NodePin endPin
        )
        {
            if (
                startPin == null ||
                endPin == null
            )
            {
                return false;
            }

            foreach (
                ConnectionLine line
                in startPin.connections
            )
            {
                if (
                    line != null &&
                    line.startPin == startPin &&
                    line.endPin == endPin
                )
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 현재 생성 중인 임시 연결선을 제거합니다.
        /// 기본 호출에서는 취소 로그도 함께 출력합니다.
        /// </summary>
        public void CancelConnection()
        {
            CancelConnection(true);
        }

        /// <summary>
        /// 현재 생성 중인 임시 연결선을 제거하고
        /// 연결 드래그 상태를 초기화합니다.
        /// </summary>
        private void CancelConnection(
            bool printLog
        )
        {
            bool hadConnection =
                tempLine != null ||
                currentDraggingPin != null;

            if (tempLine != null)
            {
                Destroy(tempLine.gameObject);
                tempLine = null;
            }

            currentDraggingPin = null;

            if (
                printLog &&
                hadConnection
            )
            {
                Debug.LogWarning(
                    "[노드 연결 취소] " +
                    "입력 핀에 정상적으로 드롭되지 않았습니다."
                );
            }
        }

        /// <summary>
        /// 로그에 표시할 블록 ID와 타입 문자열을 만듭니다.
        /// </summary>
        private string GetNodeDescription(
            BlockNode node
        )
        {
            if (node == null)
            {
                return "null";
            }

            string type =
                string.IsNullOrWhiteSpace(
                    node.blockType
                )
                    ? node.blockName
                    : node.blockType;

            return
                $"{type} (ID: {node.blockId})";
        }
    }
}
