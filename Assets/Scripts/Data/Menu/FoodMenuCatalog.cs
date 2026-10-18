using System;
using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 시뮬레이션에 등장하는 메뉴 목록입니다. 메뉴 이름, 음식 프리팹, 권장 조리시간을 한 곳에서 관리합니다.
    ///
    /// - Assets/Resources/FoodMenuCatalog.asset 에 두면 빌드(Quest)에도 포함됩니다.
    /// - 메뉴판에 적은 이름이 menuName(또는 aliases)과 같으면 그 프리팹이 음식으로 나옵니다.
    /// - 목록이 비어 있거나 에셋이 없으면 기존 방식(고정 6개 메뉴, 키워드 매칭)으로 동작합니다.
    ///
    /// 새 메뉴를 추가하려면 entries 에 항목을 추가하고 프리팹을 연결하세요.
    /// </summary>
    [CreateAssetMenu(fileName = "FoodMenuCatalog", menuName = "Block-Block/Food Menu Catalog")]
    public class FoodMenuCatalog : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("메뉴판에 적는 메뉴 이름입니다. 이 이름과 정확히 같아야 연결됩니다.")]
            public string menuName;

            [Tooltip("손님 테이블에 놓일 음식 프리팹입니다. 바닥 중앙이 피벗이고 실제 크기(m)로 맞춰진 것을 권장합니다.")]
            public GameObject prefab;

            [Tooltip("조리 시간(초)의 권장값입니다. 위자드의 메뉴별 조리시간 기본값으로 쓰입니다.")]
            public float recommendedCookSeconds = 15f;

            [Tooltip("켜면 프리팹에 그릇이나 접시가 이미 포함된 것으로 보고 기본 접시를 따로 붙이지 않습니다.")]
            public bool includesPlate = true;

            [Tooltip("같은 메뉴로 취급할 다른 이름들입니다. (예: 소고기국밥)")]
            public string[] aliases;
        }

        public List<Entry> entries = new List<Entry>();
    }
}
