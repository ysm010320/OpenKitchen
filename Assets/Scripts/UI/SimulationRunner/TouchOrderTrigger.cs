using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// VR 손이나 플레이어가 주문 말풍선에 닿으면 해당 테이블의 주문을 요청합니다.
    /// </summary>
    public class TouchOrderTrigger : MonoBehaviour
    {
        public RestaurantTable table;

        public void ActivateFromControllerRay()
        {
            table?.TryRequestOrder();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (
                table == null ||
                other.GetComponent<TestGuest>() != null ||
                other.gameObject.name.Contains("Guest")
            )
            {
                return;
            }

            table.TryRequestOrder();
        }
    }
}
