using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 응대 체험에서 손으로 집어 나르는 물건입니다(물·기본찬 세트, 결제 카드, 치울 그릇).
    /// 손(컨트롤러)이 닿거나 마우스로 누르면 SimulationRunner 에 집기를 요청합니다.
    /// </summary>
    public class HospitalityItem : MonoBehaviour
    {
        public enum Kind { WaterSet, PaymentCard, DirtyDish, Towel, BusTray }

        public SimulationRunner runner;
        public Kind kind;
        public int tableId;

        // 지금 손에 들려 있는지
        public bool isHeld;
        // 결제 카드: 결제가 끝났는지
        public bool isPaid;
        // 할 일을 마쳐서 더 이상 집을 수 없는지
        public bool isDone;
        // 결제 카드: 테이블이 아니라 계산대(단상)에서 돌려드리는지
        public bool returnAtPodium;
        // 치울 그릇: 손에 든 쟁반 위에 실려 있는지
        public bool onTray;

        private void OnMouseDown()
        {
            runner?.PickupHospitalityItem(this, null);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (runner == null || isHeld || isDone || onTray) return;
            // 플레이어 몸(CharacterController)이 테이블 옆을 지나가며 닿은 것은 집기가 아닙니다.
            if (other is CharacterController) return;
            if (other.GetComponentInParent<TestGuest>() != null) return;
            if (other.gameObject.name.Contains("Guest")) return;
            // 다른 물건(들고 있는 음식·그릇)이나 테이블에 닿은 것은 손이 아니므로 무시합니다.
            if (other.GetComponentInParent<HospitalityItem>() != null) return;
            if (other.GetComponentInParent<ReadyFoodItem>() != null) return;
            if (other.GetComponentInParent<RestaurantTable>() != null) return;
            if (other.GetComponentInParent<TouchTableTrigger>() != null) return;

            runner.PickupHospitalityItem(this, other.transform);
        }
    }

    /// <summary>응대 체험 안내 카드(맞이하기 등)를 레이로 눌렀을 때 실행할 동작입니다.</summary>
    public class HospitalityActionTarget : MonoBehaviour
    {
        public System.Action onActivate;

        public void Activate()
        {
            onActivate?.Invoke();
        }
    }
}
