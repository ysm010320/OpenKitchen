using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using NodeSystem;

namespace Simulation.Compiler
{
    /// <summary>
    /// 블록 에디터의 노드 그래프를 실행 가능한
    /// CommandData 목록과 JSON으로 변환합니다.
    ///
    /// 주요 기능:
    /// - 실제 연결선을 기준으로 시작 노드 검색
    /// - 연결 순서대로 그래프 순회
    /// - 블록별 CommandData 생성
    /// - SpawnGuest와 SetGender 병합
    /// - PopulationGuest 데이터 변환
    /// - FoodComplaint 데이터 변환
    /// </summary>
    public class GraphCompiler : MonoBehaviour
    {
        /// <summary>
        /// 현재 화면의 블록과 연결선을 읽어
        /// 시뮬레이션 실행용 JSON을 생성합니다.
        /// </summary>
        public static string CompileGraphToJSON()
        {
            BlockNode[] allNodes =
                FindObjectsOfType<BlockNode>();

            if (
                allNodes == null ||
                allNodes.Length == 0
            )
            {
                Debug.LogWarning(
                    "[GraphCompiler] 실행할 블록이 없습니다."
                );

                return string.Empty;
            }

            List<BlockNode> startNodes =
                FindStartNodes(allNodes);

            if (startNodes.Count == 0)
            {
                Debug.LogError(
                    "[GraphCompiler] 시작 노드를 찾지 못했습니다. " +
                    "그래프에 순환 연결이 있는지 확인하세요."
                );

                return string.Empty;
            }

            foreach (BlockNode startNode in startNodes)
            {
                Debug.Log(
                    "[GraphCompiler 시작 노드]\n" +
                    $"ID: {startNode.blockId}\n" +
                    $"Type: {GetNodeType(startNode)}"
                );
            }

            List<CommandData> commands =
                TraverseGraph(startNodes);

            MergeSpawnGuestAndSetGender(commands);

            CommandDataList commandList =
                new CommandDataList(
                    commands.ToArray()
                );

            string json =
                JsonUtility.ToJson(commandList);

            Debug.Log(
                "[GraphCompiler JSON]\n" +
                json
            );

            return json;
        }

        /// <summary>
        /// 실제 ConnectionLine의 도착 노드를 수집하여
        /// 다른 노드로부터 들어오는 연결이 없는 노드를 찾습니다.
        ///
        /// BlockNode.inputPins 목록이 잘못 설정돼도
        /// 실제 연결선을 기준으로 시작 노드를 판단합니다.
        /// </summary>
        private static List<BlockNode> FindStartNodes(
            BlockNode[] allNodes
        )
        {
            HashSet<BlockNode>
                nodesWithIncomingConnection =
                    new HashSet<BlockNode>();

            foreach (BlockNode node in allNodes)
            {
                if (node == null)
                {
                    continue;
                }

                foreach (
                    NodePin outputPin
                    in node.outputPins
                )
                {
                    if (outputPin == null)
                    {
                        continue;
                    }

                    foreach (
                        ConnectionLine connection
                        in outputPin.connections
                    )
                    {
                        if (
                            connection == null ||
                            connection.endPin == null ||
                            connection.endPin.parentNode ==
                                null
                        )
                        {
                            continue;
                        }

                        nodesWithIncomingConnection.Add(
                            connection.endPin.parentNode
                        );
                    }
                }
            }

            return allNodes
                .Where(
                    node =>
                        node != null &&
                        !nodesWithIncomingConnection
                            .Contains(node)
                )
                .OrderBy(node => node.blockId)
                .ToList();
        }

        /// <summary>
        /// 시작 노드부터 출력 연결선을 따라 그래프를 순회하고
        /// 각 노드를 CommandData로 변환합니다.
        /// </summary>
        private static List<CommandData> TraverseGraph(
            List<BlockNode> startNodes
        )
        {
            List<CommandData> commands =
                new List<CommandData>();

            HashSet<BlockNode> visited =
                new HashSet<BlockNode>();

            Queue<BlockNode> queue =
                new Queue<BlockNode>();

            foreach (BlockNode startNode in startNodes)
            {
                if (
                    startNode != null &&
                    visited.Add(startNode)
                )
                {
                    queue.Enqueue(startNode);
                }
            }

            while (queue.Count > 0)
            {
                BlockNode currentNode =
                    queue.Dequeue();

                Debug.Log(
                    "[GraphCompiler 노드 방문]\n" +
                    $"ID: {currentNode.blockId}\n" +
                    $"Type: {GetNodeType(currentNode)}"
                );

                CommandData command =
                    ParseNodeToCommand(currentNode);

                if (command != null)
                {
                    commands.Add(command);

                    Debug.Log(
                        "[GraphCompiler 명령 추가]\n" +
                        $"Type: {command.type}\n" +
                        $"Count: {command.count}\n" +
                        $"TableId: {command.tableId}"
                    );
                }

                foreach (
                    NodePin outputPin
                    in currentNode.outputPins
                )
                {
                    if (outputPin == null)
                    {
                        continue;
                    }

                    foreach (
                        ConnectionLine connection
                        in outputPin.connections
                    )
                    {
                        if (
                            connection == null ||
                            connection.endPin == null ||
                            connection.endPin.parentNode ==
                                null
                        )
                        {
                            continue;
                        }

                        BlockNode nextNode =
                            connection.endPin.parentNode;

                        if (visited.Add(nextNode))
                        {
                            queue.Enqueue(nextNode);
                        }
                    }
                }
            }

            return commands;
        }

        /// <summary>
        /// SpawnGuest 바로 다음 명령이 SetGender이면
        /// 성별 인원수를 SpawnGuest 명령에 합칩니다.
        /// </summary>
        private static void MergeSpawnGuestAndSetGender(
            List<CommandData> commands
        )
        {
            for (
                int i = 0;
                i < commands.Count - 1;
                i++
            )
            {
                CommandData currentCommand =
                    commands[i];

                CommandData nextCommand =
                    commands[i + 1];

                if (
                    currentCommand.type ==
                        "SpawnGuest" &&
                    nextCommand.type ==
                        "SetGender"
                )
                {
                    currentCommand.femaleCount =
                        nextCommand.count;

                    currentCommand.maleCount =
                        nextCommand.tableId;

                    int genderTotal =
                        currentCommand.femaleCount +
                        currentCommand.maleCount;

                    if (genderTotal > 0)
                    {
                        currentCommand.count =
                            genderTotal;
                    }

                    commands.RemoveAt(i + 1);
                    i--;
                }
            }
        }

        /// <summary>
        /// 하나의 BlockNode를 블록 종류에 맞는
        /// CommandData로 변환합니다.
        /// </summary>
        private static CommandData ParseNodeToCommand(
            BlockNode node
        )
        {
            if (node == null)
            {
                return null;
            }

            string type =
                GetNodeType(node);

            if (
                string.IsNullOrEmpty(type) ||
                type == "Unknown" ||
                type.Contains("Clone") ||
                type.Contains("BlockNodePrefab")
            )
            {
                Debug.LogWarning(
                    "[GraphCompiler] 알 수 없는 블록입니다. " +
                    $"ID: {node.blockId}"
                );

                return null;
            }

            if (type.Contains("PopulationGuest"))
            {
                return ParsePopulationGuestCommand(
                    node
                );
            }

            if (type.Contains("FoodComplaint"))
            {
                return ParseFoodComplaintCommand(
                    node
                );
            }

            int nodeValue =
                node.GetParameterValue();

            string textValue =
                node.GetParameterStringValue();

            int count = nodeValue;
            int tableId = nodeValue;
            string textParam = string.Empty;

            if (type.Contains("WaitNextGuest"))
            {
                type = "WaitNextGuest";

                count =
                    nodeValue > 0
                        ? nodeValue
                        : 10;
            }
            else if (type.Contains("SpawnGuest"))
            {
                type = "SpawnGuest";

                count =
                    nodeValue > 0
                        ? nodeValue
                        : 1;
            }
            else if (
                type.Contains("Move") ||
                type.Contains("Table")
            )
            {
                type = "MoveToTable";

                tableId =
                    nodeValue >= 0
                        ? nodeValue
                        : 0;
            }
            else if (type.Contains("Sit"))
            {
                type = "Sit";
            }
            else if (type.Contains("ChooseFood"))
            {
                type = "ChooseFood";

                count =
                    nodeValue > 0
                        ? nodeValue
                        : 1;
            }
            else if (
                type.Contains("OrderFood") ||
                type.Contains("Order")
            )
            {
                type = "OrderFood";
                textParam = textValue;
            }
            else if (
                type.Contains("MakeFood") ||
                type.Contains("Make")
            )
            {
                type = "MakeFood";
            }
            else if (
                type.Contains("WaitFood") ||
                type.Contains("Time")
            )
            {
                type = "WaitFood";

                count =
                    nodeValue > 0
                        ? nodeValue
                        : 5;
            }
            else if (
                type.Contains("SetGender") ||
                type.Contains("Gender")
            )
            {
                type = "SetGender";

                count = Mathf.Max(
                    0,
                    nodeValue
                );

                tableId = Mathf.Max(
                    0,
                    node.GetParameterValue2()
                );
            }
            else if (
                type.Contains("EatFood") ||
                type.Contains("Eat")
            )
            {
                type = "EatFood";

                count =
                    nodeValue > 0
                        ? nodeValue
                        : 5;
            }

            return new CommandData(
                type,
                count,
                tableId,
                textParam
            );
        }

        /// <summary>
        /// BlockNode의 blockType을 우선 사용하고,
        /// 비어 있다면 blockName을 반환합니다.
        /// </summary>
        private static string GetNodeType(
            BlockNode node
        )
        {
            if (node == null)
            {
                return string.Empty;
            }

            return
                string.IsNullOrWhiteSpace(
                    node.blockType
                )
                    ? node.blockName
                    : node.blockType;
        }

        /// <summary>
        /// PopulationGuestBlock의 슬라이더 값을 읽어
        /// PopulationGuest 명령으로 변환합니다.
        /// </summary>
        private static CommandData
            ParsePopulationGuestCommand(
                BlockNode node
            )
        {
            PopulationGuestBlock populationBlock =
                node.GetComponent<
                    PopulationGuestBlock
                >();

            if (populationBlock == null)
            {
                populationBlock =
                    node.GetComponentInChildren<
                        PopulationGuestBlock
                    >(true);
            }

            if (populationBlock == null)
            {
                Debug.LogError(
                    "[GraphCompiler] " +
                    "PopulationGuestBlock 컴포넌트가 " +
                    $"없습니다. 블록 ID: {node.blockId}"
                );

                return null;
            }

            populationBlock.SyncValuesFromSliders();

            int totalGuestCount =
                populationBlock
                    .CalculateTotalGuestCount();

            int maleCount =
                populationBlock
                    .CalculateMaleGuestCount();

            int femaleCount =
                populationBlock
                    .CalculateFemaleGuestCount();

            CommandData command =
                new CommandData(
                    "PopulationGuest",
                    totalGuestCount,
                    0,
                    string.Empty
                );

            command.totalPopulation =
                populationBlock.TotalPopulation;

            command.guestPercent =
                populationBlock.GuestPercent;

            command.malePercent =
                populationBlock.MalePercent;

            command.totalGuestCount =
                totalGuestCount;

            command.maleCount =
                maleCount;

            command.femaleCount =
                femaleCount;

            command.spawnInterval =
                Mathf.Max(
                    0.1f,
                    populationBlock.SpawnInterval
                );

            Debug.Log(
                "[PopulationGuest 변환]\n" +
                $"전체 인구: {command.totalPopulation}\n" +
                $"손님 수: {command.totalGuestCount}\n" +
                $"남성: {command.maleCount}\n" +
                $"여성: {command.femaleCount}\n" +
                $"생성 간격: {command.spawnInterval}"
            );

            return command;
        }

        /// <summary>
        /// FoodComplaintBlock의 TextMeshPro UI 값을 읽어
        /// FoodComplaint 명령으로 변환합니다.
        /// </summary>
        private static CommandData
            ParseFoodComplaintCommand(
                BlockNode node
            )
        {
            FoodComplaintBlock complaintBlock =
                node.GetComponent<
                    FoodComplaintBlock
                >();

            if (complaintBlock == null)
            {
                complaintBlock =
                    node.GetComponentInChildren<
                        FoodComplaintBlock
                    >(true);
            }

            if (complaintBlock == null)
            {
                Debug.LogError(
                    "[GraphCompiler] " +
                    "FoodComplaintBlock 컴포넌트가 " +
                    $"없습니다. 블록 ID: {node.blockId}"
                );

                return null;
            }

            CommandData command =
                new CommandData("FoodComplaint");

            command.complaintRuleId =
                node.blockId;

            command.complaintTarget =
                complaintBlock.Target;

            command.complaintType =
                complaintBlock.ComplaintType;

            command.occurrenceChance =
                Mathf.Clamp(
                    complaintBlock.Chance,
                    0f,
                    100f
                );

            command.complaintTimeLimit =
                Mathf.Max(
                    1f,
                    complaintBlock.TimeLimit
                );

            command.complaintMessage =
                complaintBlock.Message;

            command.maxConcurrentComplaints = 1;

            Debug.Log(
                "[FoodComplaint 변환]\n" +
                $"규칙 ID: {command.complaintRuleId}\n" +
                $"대상: {command.complaintTarget}\n" +
                $"유형: {command.complaintType}\n" +
                $"확률: {command.occurrenceChance}%\n" +
                $"제한 시간: {command.complaintTimeLimit}초\n" +
                $"문구: {command.complaintMessage}"
            );

            return command;
        }
    }
}