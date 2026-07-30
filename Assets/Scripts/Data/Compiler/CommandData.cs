using System;
using UnityEngine;

namespace Simulation.Compiler
{
    /// <summary>
    /// 블록 그래프에서 생성된 명령 하나의 직렬화 데이터를 저장합니다.
    /// 기존 명령 필드와 음식 불만 블록 필드를 포함한 전체 코드입니다.
    /// </summary>
    [Serializable]
    public class CommandData
    {
        [Header("기본 명령 정보")]
        public string type;
        public int count;
        public int tableId;
        public string textParam;

        [Header("성별 손님 수")]
        public int maleCount;
        public int femaleCount;

        [Header("PopulationGuest 블록 정보")]
        public int totalPopulation;
        public float guestPercent;
        public float malePercent;
        public int totalGuestCount;
        public float spawnInterval;

        [Header("FoodComplaint 블록 정보")]
        public int complaintRuleId;
        public string complaintTarget;
        public string complaintType;
        public float occurrenceChance;
        public float complaintTimeLimit;
        public string complaintMessage;
        public int maxConcurrentComplaints;

        /// <summary>
        /// 명령 종류와 공통 파라미터를 초기화하고 블록별 안전한 기본값을 지정합니다.
        /// </summary>
        public CommandData(
            string type,
            int count = 1,
            int tableId = 0,
            string textParam = ""
        )
        {
            this.type = type;
            this.count = count;
            this.tableId = tableId;
            this.textParam = textParam;

            maleCount = 0;
            femaleCount = 0;

            totalPopulation = 0;
            guestPercent = 0f;
            malePercent = 0f;
            totalGuestCount = 0;
            spawnInterval = 5f;

            complaintRuleId = 0;
            complaintTarget = "현재 손님";
            complaintType = "음식 지연";
            occurrenceChance = 20f;
            complaintTimeLimit = 30f;
            complaintMessage =
                "음식이 아직 안 나왔어요!";
            maxConcurrentComplaints = 1;
        }
    }

    /// <summary>
    /// JsonUtility가 명령 배열을 직렬화할 수 있도록 감싸는 최상위 데이터입니다.
    /// </summary>
    [Serializable]
    public class CommandDataList
    {
        public CommandData[] commands;

        /// <summary>
        /// 컴파일된 명령 배열을 저장합니다.
        /// </summary>
        public CommandDataList(
            CommandData[] commands
        )
        {
            this.commands = commands;
        }
    }
}
