using UnityEngine;

namespace Simulation
{
    public class ReadyFoodItem : MonoBehaviour
    {
        public SimulationRunner runner;
        public int tableId;
        public FoodOrderUnit unit;

        private void OnMouseDown()
        {
            runner?.PickupTableOrder(tableId, unit);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (
                other.GetComponent<TestGuest>() == null &&
                !other.gameObject.name.Contains("Guest")
            )
            {
                // 어느 손(컨트롤러)이 닿았는지 넘겨야 그 손에 붙습니다.
                // 안 넘기면 항상 오른손 우선으로 붙어버립니다.
                runner?.PickupTableOrder(tableId, unit, other.transform);
            }
        }
    }

    public class FoodPickupButtonBillboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            if (Camera.main == null)
            {
                return;
            }

            Vector3 direction = transform.position - Camera.main.transform.position;
            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(direction);
            }
        }
    }
}
