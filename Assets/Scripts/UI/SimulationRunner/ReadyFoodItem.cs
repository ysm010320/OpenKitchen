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
                runner?.PickupTableOrder(tableId, unit);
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
