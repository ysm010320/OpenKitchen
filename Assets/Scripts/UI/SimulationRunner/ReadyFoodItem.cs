using UnityEngine;

namespace Simulation
{
    public class ReadyFoodItem : MonoBehaviour
    {
        public SimulationRunner runner;
        public int tableId;
        public GameObject dishObject;
        public string menuName;

        private void OnMouseDown()
        {
            runner?.PickupTableOrder(tableId, dishObject != null ? dishObject : gameObject, null);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (
                other.GetComponent<TestGuest>() == null &&
                !other.gameObject.name.Contains("Guest")
            )
            {
                runner?.PickupTableOrder(tableId, dishObject != null ? dishObject : gameObject, other.transform);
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
