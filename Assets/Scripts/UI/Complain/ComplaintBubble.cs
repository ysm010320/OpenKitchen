using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 기존 말풍선 UI 프리팹에 붙이는 컴포넌트입니다.
    /// 메시지와 남은 시간을 표시하고 터치 입력을 불만 인스턴스에 전달합니다.
    /// </summary>
    public sealed class ComplaintBubble : MonoBehaviour
    {
        [Header("기존 말풍선 UI")]
        [SerializeField] private Text messageText;
        [SerializeField] private Text timerText;
        [SerializeField] private Text stateText;
        [SerializeField] private Button touchButton;

        [Header("손님 기준 위치")]
        [SerializeField]
        private Vector3 localOffset =
            new Vector3(0f, 2.1f, 0f);

        private ComplaintInstance complaint;
        private Camera mainCamera;

        /// <summary>
        /// 말풍선을 특정 불만과 연결하고 터치 버튼 이벤트를 등록합니다.
        /// </summary>
        public void Initialize(
            ComplaintInstance targetComplaint
        )
        {
            complaint = targetComplaint;
            mainCamera = Camera.main;

            transform.localPosition = localOffset;

            if (messageText != null)
            {
                messageText.text = complaint.Message;
            }

            if (touchButton != null)
            {
                touchButton.onClick.RemoveListener(
                    AcceptComplaint
                );
                touchButton.onClick.AddListener(
                    AcceptComplaint
                );
            }

            RefreshVisuals();
        }

        /// <summary>
        /// 매 프레임 카메라를 바라보게 하고 시간과 상태 문구를 갱신합니다.
        /// </summary>
        private void LateUpdate()
        {
            if (complaint == null)
            {
                return;
            }

            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (mainCamera != null)
            {
                Vector3 direction =
                    transform.position -
                    mainCamera.transform.position;

                if (direction.sqrMagnitude > 0.001f)
                {
                    transform.rotation =
                        Quaternion.LookRotation(direction);
                }
            }

            RefreshVisuals();
        }

        /// <summary>
        /// 플레이어가 UI 버튼이나 VR 터치 트리거를 작동시켰을 때 호출합니다.
        /// </summary>
        public void AcceptComplaint()
        {
            if (complaint == null)
            {
                return;
            }

            complaint.Accept();
            RefreshVisuals();
        }

        /// <summary>
        /// 현재 불만 상태에 맞춰 타이머와 상태 텍스트를 표시합니다.
        /// </summary>
        private void RefreshVisuals()
        {
            if (complaint == null)
            {
                return;
            }

            if (timerText != null)
            {
                int seconds =
                    Mathf.CeilToInt(
                        complaint.RemainingTime
                    );

                timerText.text =
                    $"00:{seconds:00}";
            }

            if (stateText != null)
            {
                switch (complaint.Status)
                {
                    case ComplaintStatus.WaitingForTouch:
                        stateText.text = "터치해서 확인";
                        break;

                    case ComplaintStatus.Accepted:
                        stateText.text = "해결 진행 중";
                        break;

                    case ComplaintStatus.Resolved:
                        stateText.text = "해결 완료";
                        break;

                    case ComplaintStatus.Failed:
                        stateText.text = "응대 시간 초과";
                        break;
                }
            }
        }
    }
}
