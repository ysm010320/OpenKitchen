using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 테이블이 플레이어와 충돌했을 때
    /// 해당 테이블 번호를 SimulationRunner에 전달하는 트리거
    /// </summary>
    public class TouchTableTrigger : MonoBehaviour
    {
        public SimulationRunner runner;
        public int tableId;

        private void Awake()
        {
            RefreshTableIdFromParent();
        }

        private void RefreshTableIdFromParent()
        {
            RestaurantTable table = GetComponentInParent<RestaurantTable>();
            if (table != null)
            {
                tableId = table.tableId;
                return;
            }

            Transform current = transform;
            while (current != null)
            {
                const string prefix = "Table_";
                if (current.name.StartsWith(prefix) &&
                    int.TryParse(current.name.Substring(prefix.Length), out int parsedId))
                {
                    tableId = parsedId;
                    return;
                }
                current = current.parent;
            }
        }

        /// <summary>
        /// 손님과 UI 오브젝트를 제외한 충돌을
        /// 테이블 터치 입력으로 처리
        /// </summary>
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<TestGuest>() != null)
            {
                return;
            }

            if (other.gameObject.name.Contains("Guest"))
            {
                return;
            }

            if (other.gameObject.name.Contains("Canvas"))
            {
                return;
            }

            if (other.gameObject.name.Contains("Text"))
            {
                return;
            }

            if (runner != null)
            {
                RefreshTableIdFromParent();
                runner.OnTableTouched(tableId);
            }
        }
    }
}
