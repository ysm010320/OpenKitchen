using System.Collections.Generic;
using UnityEngine;

namespace NodeSystem
{
    /// <summary>
    /// 노드 그래프 전체 저장 데이터입니다.
    /// </summary>
    [System.Serializable]
    public class NodeGraphSaveData
    {
        public List<NodeSaveData> nodes =
            new List<NodeSaveData>();

        public List<ConnectionSaveData> connections =
            new List<ConnectionSaveData>();
    }

    /// <summary>
    /// 노드 하나의 공통 값과 전용 블록 값을 저장합니다.
    /// 음식 불만 블록 저장 필드를 포함한 전체 코드입니다.
    /// </summary>
    [System.Serializable]
    public class NodeSaveData
    {
        public int blockId;
        public string blockType;
        public Vector2 position;
        public string parameter1;
        public string parameter2;
        public string[] menuOptions;
        public int[] selectedGroupSizes;

        [Header("PopulationGuest 저장값")]
        public int totalPopulation;
        public float guestPercent;
        public float malePercent;
        public float spawnInterval;

        [Header("FoodComplaint 저장값")]
        public string complaintTarget;
        public string complaintType;
        public float occurrenceChance;
        public float complaintTimeLimit;
        public string complaintMessage;
    }

    /// <summary>
    /// 두 노드 핀 사이의 연결 정보를 저장합니다.
    /// </summary>
    [System.Serializable]
    public class ConnectionSaveData
    {
        public int startBlockId;
        public int startPinIndex;
        public int endBlockId;
        public int endPinIndex;
    }
}

