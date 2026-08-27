using System.Collections.Generic;
using UnityEngine;

namespace NodeSystem
{
    /// <summary>
    /// NodeWorkspaceManager의 그래프 저장 및 불러오기 기능을 담당
    ///
    /// 주요 기능
    /// - 노드 정보 저장
    /// - 연결선 정보 저장
    /// - PopulationGuest 전용 값 저장 및 복구
    /// - PlayerPrefs를 이용한 JSON 저장 및 불러오기
    /// </summary>
    public partial class NodeWorkspaceManager
    {
        /// <summary>
        /// 현재 생성된 모든 블록과 연결 정보를 수집하여
        /// JSON으로 변환한 뒤 PlayerPrefs에 저장
        /// </summary>
        public void SaveGraph()
        {
            BlockEditorRestaurantProfile.SaveAndApplyCurrent();

            if (nodeLayer == null)
            {
                Debug.LogError(
                    "Node Layer가 연결되지 않았습니다."
                );

                return;
            }

            NodeGraphSaveData saveData =
                new NodeGraphSaveData();

            BlockNode[] nodes =
                nodeLayer.GetComponentsInChildren
                    <BlockNode>();

            foreach (BlockNode node in nodes)
            {
                NodeSaveData nodeData =
                    new NodeSaveData();

                nodeData.blockId =
                    node.blockId;

                nodeData.blockType =
                    node.blockType;

                nodeData.position =
                    node.rectTransform.anchoredPosition;

                nodeData.parameter1 =
                    node.parameterInput != null
                        ? node.parameterInput.text
                        : string.Empty;

                nodeData.parameter2 =
                    node.parameterInput2 != null
                        ? node.parameterInput2.text
                        : string.Empty;

                if (node.blockType == "GuestOrder")
                {
                    nodeData.menuOptions = node.GetMenuOptions();
                }

                if (node.blockType == "GuestArrival")
                {
                    GuestArrivalBlock arrivalBlock =
                        node.GetComponent<GuestArrivalBlock>();

                    if (arrivalBlock != null)
                    {
                        arrivalBlock.SyncValuesFromUI();
                        nodeData.totalPopulation = arrivalBlock.TotalPopulation;
                        nodeData.guestPercent = arrivalBlock.GuestPercent;
                        nodeData.spawnInterval = arrivalBlock.ArrivalInterval;
                        nodeData.selectedGroupSizes = arrivalBlock.SelectedGroupSizes;
                    }
                }

                if (node.blockType == "PopulationGuest")
                {
                    PopulationGuestBlock populationBlock =
                        node.GetComponent<PopulationGuestBlock>();

                    if (populationBlock == null)
                    {
                        populationBlock =
                            node.GetComponentInChildren<PopulationGuestBlock>(true);
                    }

                    if (populationBlock != null)
                    {
                        // 저장 직전에 현재 슬라이더 값을 실제 필드에 동기화
                        populationBlock.SyncValuesFromSliders();

                        nodeData.totalPopulation =
                            populationBlock.TotalPopulation;

                        nodeData.guestPercent =
                            populationBlock.GuestPercent;

                        nodeData.malePercent =
                            populationBlock.MalePercent;

                        nodeData.spawnInterval =
                            populationBlock.SpawnInterval;

                        Debug.Log(
                            $"PopulationGuest 저장: " +
                            $"인구={nodeData.totalPopulation}, " +
                            $"손님비율={nodeData.guestPercent}, " +
                            $"남성비율={nodeData.malePercent}, " +
                            $"간격={nodeData.spawnInterval}"
                        );
                    }
                }

                if (
                    node.blockType == "FoodComplaint" ||
                    node.blockType == "ComplaintRule"
                )
                {
                    FoodComplaintBlock complaintBlock =
                        node.GetComponentInChildren<FoodComplaintBlock>(true);

                    if (complaintBlock != null)
                    {
                        nodeData.complaintTarget = complaintBlock.Target;
                        nodeData.complaintType = complaintBlock.ComplaintType;
                        nodeData.occurrenceChance = complaintBlock.Chance;
                        nodeData.complaintTimeLimit = complaintBlock.TimeLimit;
                        nodeData.complaintMessage = complaintBlock.Message;
                    }
                }

                saveData.nodes.Add(nodeData);
            }

            foreach (BlockNode node in nodes)
            {
                for (
                    int i = 0;
                    i < node.outputPins.Count;
                    i++
                )
                {
                    NodePin outputPin =
                        node.outputPins[i];

                    if (outputPin == null)
                    {
                        continue;
                    }

                    foreach (
                        ConnectionLine line
                        in outputPin.connections
                    )
                    {
                        if (
                            line == null ||
                            line.endPin == null ||
                            line.endPin.parentNode == null
                        )
                        {
                            continue;
                        }

                        ConnectionSaveData connectionData =
                            new ConnectionSaveData();

                        connectionData.startBlockId =
                            node.blockId;

                        connectionData.startPinIndex = i;

                        connectionData.endBlockId =
                            line.endPin.parentNode.blockId;

                        connectionData.endPinIndex =
                            line.endPin.parentNode
                                .inputPins
                                .IndexOf(line.endPin);

                        saveData.connections.Add(
                            connectionData
                        );
                    }
                }
            }

            string json =
                JsonUtility.ToJson(
                    saveData,
                    true
                );

            PlayerPrefs.SetString(
                "BlockSaveData",
                json
            );

            PlayerPrefs.Save();

            Debug.Log(
                "블록 그래프 저장 완료:\n" +
                json
            );
        }

        /// <summary>
        /// PlayerPrefs에 저장된 JSON을 읽어
        /// 블록과 연결선을 이전 상태로 복원
        /// </summary>
        public void LoadGraph()
        {
            if (
                nodeLayer == null ||
                lineLayer == null
            )
            {
                // 위저드 씬에는 노드/라인 레이어가 없을 수 있으므로 에러를 내지 않습니다.
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name ==
                    "BlockEditorWizard")
                    return;

                Debug.LogError(
                    "Node Layer 또는 Line Layer가 " +
                    "연결되지 않았습니다."
                );

                return;
            }

            string json =
                PlayerPrefs.GetString(
                    "BlockSaveData",
                    string.Empty
                );

            if (string.IsNullOrEmpty(json))
            {
                Debug.Log(
                    "저장된 블록 그래프가 없습니다."
                );

                return;
            }

            // 에디터에서는 즉시 삭제해야 기존 노드가 남은 채 중복 생성되지 않음.
            for (int i = nodeLayer.childCount - 1; i >= 0; i--)
            {
                GameObject child = nodeLayer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            for (int i = lineLayer.childCount - 1; i >= 0; i--)
            {
                GameObject child = lineLayer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            NodeGraphSaveData saveData =
                JsonUtility.FromJson
                    <NodeGraphSaveData>(json);

            if (saveData == null)
            {
                Debug.LogError(
                    "저장된 그래프 데이터를 " +
                    "불러오지 못했습니다."
                );

                return;
            }

            Dictionary<int, BlockNode> nodeMap =
                new Dictionary<int, BlockNode>();

            foreach (
                NodeSaveData nodeData
                in saveData.nodes
            )
            {
                /*
                 * 저장된 blockType을 전달하기 때문에
                 * PopulationGuest는 전용 프리팹으로 생성
                 */
                BlockNode node =
                    CreateNode(
                        nodeData.position,
                        nodeData.blockType
                    );

                if (node == null)
                {
                    continue;
                }

                node.blockId =
                    nodeData.blockId;

                if (node.parameterInput != null)
                {
                    node.parameterInput.text =
                        nodeData.parameter1;
                }

                if (node.parameterInput2 != null)
                {
                    node.parameterInput2.text =
                        nodeData.parameter2;
                }

                if (nodeData.blockType == "GuestOrder")
                {
                    node.SetMenuOptions(nodeData.menuOptions);
                }

                if (nodeData.blockType == "GuestArrival")
                {
                    GuestArrivalBlock arrivalBlock =
                        node.GetComponent<GuestArrivalBlock>();

                    if (arrivalBlock != null)
                    {
                        arrivalBlock.SetValues(
                            nodeData.totalPopulation > 0 ? nodeData.totalPopulation : 100,
                            nodeData.guestPercent > 0f ? nodeData.guestPercent : 30f,
                            nodeData.spawnInterval > 0f ? nodeData.spawnInterval : 8f,
                            nodeData.selectedGroupSizes
                        );
                    }
                }

                // PopulationGuest 전용 저장값 복구
                if (nodeData.blockType == "PopulationGuest")
                {
                    PopulationGuestBlock populationBlock =
                        node.GetComponent<PopulationGuestBlock>();

                    if (populationBlock == null)
                    {
                        populationBlock =
                            node.GetComponentInChildren
                                <PopulationGuestBlock>(true);
                    }

                    if (populationBlock != null)
                    {
                        int loadedPopulation =
                            nodeData.totalPopulation;

                        float loadedGuestPercent =
                            nodeData.guestPercent;

                        float loadedMalePercent =
                            nodeData.malePercent;

                        float loadedSpawnInterval =
                            nodeData.spawnInterval;

                        /*
                         * 예전에 저장된 JSON에는 새 필드가 없어서
                         * 기본값 0으로 불러올 수 있다.
                         * 그 경우 합리적인 기본값을 사용한다.
                         */
                        if (loadedPopulation <= 0)
                        {
                            loadedPopulation = 100;
                        }

                        if (loadedSpawnInterval <= 0f)
                        {
                            loadedSpawnInterval = 5f;
                        }

                        populationBlock.SetValues(
                            loadedPopulation,
                            loadedGuestPercent,
                            loadedMalePercent,
                            loadedSpawnInterval
                        );

                        Debug.Log(
                            $"PopulationGuest 불러오기: " +
                            $"인구={loadedPopulation}, " +
                            $"손님비율={loadedGuestPercent}, " +
                            $"남성비율={loadedMalePercent}, " +
                            $"간격={loadedSpawnInterval}"
                        );
                    }
                    else
                    {
                        Debug.LogError(
                            "PopulationGuest 값을 불러올 수 없습니다. " +
                            "프리팹에 PopulationGuestBlock 컴포넌트가 없습니다."
                        );
                    }
                }

                if (
                    nodeData.blockType == "FoodComplaint" ||
                    nodeData.blockType == "ComplaintRule"
                )
                {
                    FoodComplaintBlock complaintBlock =
                        node.GetComponentInChildren<FoodComplaintBlock>(true);

                    if (complaintBlock != null)
                    {
                        complaintBlock.SetValues(
                            nodeData.complaintTarget,
                            nodeData.complaintType,
                            nodeData.occurrenceChance,
                            nodeData.complaintTimeLimit,
                            nodeData.complaintMessage
                        );
                    }
                }

                nodeMap.Add(
                    node.blockId,
                    node
                );

                if (
                    node.blockId >= nextBlockId
                )
                {
                    nextBlockId =
                        node.blockId + 1;
                }
            }

            foreach (
                ConnectionSaveData connectionData
                in saveData.connections
            )
            {
                if (
                    !nodeMap.ContainsKey(
                        connectionData.startBlockId
                    )
                )
                {
                    continue;
                }

                if (
                    !nodeMap.ContainsKey(
                        connectionData.endBlockId
                    )
                )
                {
                    continue;
                }

                BlockNode startNode =
                    nodeMap[
                        connectionData.startBlockId
                    ];

                BlockNode endNode =
                    nodeMap[
                        connectionData.endBlockId
                    ];

                if (
                    connectionData.startPinIndex < 0 ||
                    connectionData.startPinIndex >=
                        startNode.outputPins.Count
                )
                {
                    continue;
                }

                if (
                    connectionData.endPinIndex < 0 ||
                    connectionData.endPinIndex >=
                        endNode.inputPins.Count
                )
                {
                    continue;
                }

                NodePin startPin =
                    startNode.outputPins[
                        connectionData.startPinIndex
                    ];

                NodePin endPin =
                    endNode.inputPins[
                        connectionData.endPinIndex
                    ];

                if (
                    startPin == null ||
                    endPin == null ||
                    connectionLinePrefab == null
                )
                {
                    continue;
                }

                GameObject lineObject =
                    Instantiate(
                        connectionLinePrefab,
                        lineLayer
                    );

                ConnectionLine line =
                    lineObject.GetComponent
                        <ConnectionLine>();

                if (line == null)
                {
                    Destroy(lineObject);
                    continue;
                }

                line.startPin = startPin;
                line.endPin = endPin;
                line.EnableRightClick();

                line.UpdateLinePosition();

                startPin.connections.Add(line);
                endPin.connections.Add(line);
            }

            Debug.Log(
                "블록 그래프 불러오기 완료"
            );
        }
    }
}
