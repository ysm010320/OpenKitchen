using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using System.Collections;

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
        private Color normalBackgroundColor = new Color(1f, 0.82f, 0.25f, 0.98f);
        private Coroutine failureColorRoutine;
        private Coroutine successColorRoutine;
        private bool successVisualActive;

        public static ComplaintBubble CreateRuntime(Transform parent)
        {
            Font font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 32);
            GameObject root = new GameObject("RuntimeComplaintBubble");
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * 0.0035f;

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;
            root.AddComponent<GraphicRaycaster>();
            root.AddComponent<TrackedDeviceGraphicRaycaster>();
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(330f, 170f);

            Image background = root.AddComponent<Image>();
            background.color = new Color(1f, 0.82f, 0.25f, 0.98f);
            Button button = root.AddComponent<Button>();
            button.targetGraphic = background;

            BoxCollider touchCollider = root.AddComponent<BoxCollider>();
            touchCollider.isTrigger = true;
            touchCollider.size = new Vector3(330f, 170f, 20f);

            Text message = CreateRuntimeText(root.transform, "Message", font,
                new Vector2(0.04f, 0.43f), new Vector2(0.96f, 0.94f), 27);
            Text timer = CreateRuntimeText(root.transform, "Timer", font,
                new Vector2(0.05f, 0.08f), new Vector2(0.35f, 0.4f), 25);
            Text state = CreateRuntimeText(root.transform, "State", font,
                new Vector2(0.36f, 0.08f), new Vector2(0.95f, 0.4f), 23);

            ComplaintBubble bubble = root.AddComponent<ComplaintBubble>();
            bubble.messageText = message;
            bubble.timerText = timer;
            bubble.stateText = state;
            bubble.touchButton = button;
            RuntimeComplaintTouch touch = root.AddComponent<RuntimeComplaintTouch>();
            touch.bubble = bubble;
            return bubble;
        }

        private static Text CreateRuntimeText(
            Transform parent, string objectName, Font font,
            Vector2 anchorMin, Vector2 anchorMax, int fontSize)
        {
            GameObject textObject = new GameObject(objectName);
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Text text = textObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = Color.black;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }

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

            Image background = GetComponent<Image>();
            if (background != null)
            {
                normalBackgroundColor = background.color;
            }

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

        public void ShowMissionFailed()
        {
            Image background = GetComponent<Image>();
            if (background != null)
            {
                background.color = new Color(1f, 0.3f, 0.3f, 0.98f);
            }

            if (failureColorRoutine != null)
            {
                StopCoroutine(failureColorRoutine);
            }
            failureColorRoutine = StartCoroutine(RestoreNormalColorAfterFailure());

            if (messageText != null && complaint != null)
            {
                messageText.text = $"{complaint.Message}\n미션 실패";
            }

            if (stateText != null)
            {
                stateText.text = "제한시간 초과";
            }
        }

        /// <summary>실패를 잠깐 빨간색으로 알린 뒤 원래 말풍선 색으로 복구했음.</summary>
        /// <summary>돌발상황 대응 성공을 초록색으로 2초 동안 보여준 뒤 말풍선을 없앴음.</summary>
        public void ShowMissionSuccess()
        {
            successVisualActive = true;
            Image background = GetComponent<Image>();
            if (background != null)
            {
                background.color = new Color(0.25f, 0.85f, 0.38f, 0.98f);
            }

            if (failureColorRoutine != null)
            {
                StopCoroutine(failureColorRoutine);
                failureColorRoutine = null;
            }

            if (successColorRoutine != null)
            {
                StopCoroutine(successColorRoutine);
            }

            if (messageText != null)
            {
                messageText.text = "돌발상황 대응 성공";
            }

            if (stateText != null)
            {
                stateText.text = "성공 +1";
            }

            successColorRoutine = StartCoroutine(RemoveAfterSuccess());
        }

        private IEnumerator RemoveAfterSuccess()
        {
            yield return new WaitForSeconds(2f);
            Destroy(gameObject);
        }

        private IEnumerator RestoreNormalColorAfterFailure()
        {
            yield return new WaitForSeconds(2f);

            Image background = GetComponent<Image>();
            if (background != null)
            {
                background.color = normalBackgroundColor;
            }

            failureColorRoutine = null;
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

            // 성공 표시 중에는 매 프레임 상태 문구가 덮어써지지 않게 했음.
            if (successVisualActive)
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

    public sealed class RuntimeComplaintTouch : MonoBehaviour
    {
        public ComplaintBubble bubble;

        private void OnMouseDown()
        {
            bubble?.AcceptComplaint();
        }

        public void ActivateFromControllerRay()
        {
            bubble?.AcceptComplaint();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<TestGuest>() == null &&
                !other.name.Contains("Guest"))
            {
                bubble?.AcceptComplaint();
            }
        }
    }
}
