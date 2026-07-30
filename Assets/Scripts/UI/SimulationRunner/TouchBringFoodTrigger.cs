using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 음식 가져오기 버튼이 플레이어와 충돌했을 때
    /// SimulationRunner에 입력을 전달하는 트리거
    /// </summary>
    public class TouchBringFoodTrigger : MonoBehaviour
    {
        public SimulationRunner runner;

        /// <summary>
        /// 손님과 UI 오브젝트를 제외한 충돌을
        /// 음식 가져오기 입력으로 처리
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
                runner.OnBringFoodClicked();
            }
        }
    }
}
