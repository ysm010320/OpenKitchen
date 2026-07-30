using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 대화 UI가 플레이어와 충돌했을 때
    /// SimulationRunner에 대화 진행을 알리는 트리거
    /// </summary>
    public class TouchAdvanceTrigger : MonoBehaviour
    {
        public SimulationRunner runner;

        /// <summary>
        /// 손님과 UI 오브젝트를 제외한 충돌을
        /// 대화 진행 터치로 처리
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
                runner.NotifyTouch();
            }
        }
    }
}
