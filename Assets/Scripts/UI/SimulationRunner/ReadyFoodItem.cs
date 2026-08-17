using UnityEngine;

namespace Simulation
{
    public class ReadyFoodItem : MonoBehaviour
    {
        public SimulationRunner runner;
        public int tableId;

        private void OnMouseDown()
        {
            runner?.PickupTableOrder(tableId);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (
                other.GetComponent<TestGuest>() == null &&
                !other.gameObject.name.Contains("Guest")
            )
            {
                runner?.PickupTableOrder(tableId);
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
