using TMPro;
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
        [SerializeField] private TextMeshProUGUI messageText;
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private TextMeshProUGUI stateText;
        [SerializeField] private Button touchButton;

        [Header("테이블 현황 패널 기준 위치")]
        [SerializeField]
        private Vector3 localOffset =
            new Vector3(1.05f, 2.75f, 0f);

        private ComplaintInstance complaint;
        private Coroutine successColorRoutine;
        private bool successVisualActive;

        // 새 디자인(2026-11-23): 1인칭 HUD 창과 같은 카드. 프리팹을 쓰면 이 값들은 비어 있습니다.
        private const float CardWidth = 260f;
        private const float CardScale = 0.0033f;   // 테이블 주문 현황 패널과 같은 배율
        private const float CardPad = 16f;
        private const float MessageTop = 56f;
        private const float StateHeight = 36f;
        private HudWindow window;
        private Image surface;
        private Image stateChip;
        private BoxCollider touchCollider;
        private int shownSeconds = -1;
        private int shownStatus = -1;

        public static ComplaintBubble CreateRuntime(Transform parent)
        {
            HudWindow window = HudWindow.Create("RuntimeComplaintBubble", new Vector2(CardWidth, 140f));
            window.SetMoveBarVisible(false);
            window.Canvas.sortingOrder = 200;

            GameObject root = window.gameObject;
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * CardScale;
            root.AddComponent<TrackedDeviceGraphicRaycaster>();

            float inner = CardWidth - CardPad * 2f;
            Image surface = window.Content.GetComponent<Image>();

            // 위: 빨간 "돌발상황" 칩 + 남은 시간
            Image tag = window.AddImage(window.Content, new Rect(CardPad, 16f, 92f, 28f), HudTheme.Role.DangerFill, 14);
            window.AddText(tag.rectTransform, new Rect(0f, 0f, 92f, 28f), "돌발상황", 15f,
                HudTheme.Role.OnDanger, TextAlignmentOptions.Center, true);
            TextMeshProUGUI timer = window.AddText(window.Content, new Rect(CardWidth - CardPad - 90f, 14f, 90f, 32f),
                "00:00", 22f, HudTheme.Role.Number, TextAlignmentOptions.MidlineRight, true);

            // 가운데: 손님 불만 문장
            TextMeshProUGUI message = window.AddText(window.Content, new Rect(CardPad, MessageTop, inner, 30f), "", 19f,
                HudTheme.Role.Text, TextAlignmentOptions.TopLeft);

            // 아래: 상태 버튼(터치해서 확인 → 해결 진행 중 → 해결 완료/시간 초과)
            Image stateChip = window.AddImage(window.Content, new Rect(CardPad, 100f, inner, StateHeight),
                HudTheme.Role.AccentFill, 12);
            TextMeshProUGUI state = window.AddText(stateChip.rectTransform, new Rect(0f, 0f, inner, StateHeight), "", 16f,
                HudTheme.Role.OnAccent, TextAlignmentOptions.Center, true);

            Button button = root.AddComponent<Button>();
            button.targetGraphic = surface;
            button.transition = Selectable.Transition.None;

            BoxCollider touchCollider = root.AddComponent<BoxCollider>();
            touchCollider.isTrigger = true;

            ComplaintBubble bubble = root.AddComponent<ComplaintBubble>();
            bubble.messageText = message;
            bubble.timerText = timer;
            bubble.stateText = state;
            bubble.touchButton = button;
            bubble.window = window;
            bubble.surface = surface;
            bubble.stateChip = stateChip;
            bubble.touchCollider = touchCollider;
            RuntimeComplaintTouch touch = root.AddComponent<RuntimeComplaintTouch>();
            touch.bubble = bubble;

            // 예전처럼 기본 레이어에 두고(주방 패스스루에서는 안 보임), 테이블·손님에 가려지지 않게 합니다.
            WorldUiOverlay.SetLayerRecursive(root.transform, 0);
            WorldUiOverlay.Apply(root);

            // 레이·손가락 입력은 Initialize 에서 카드 높이를 정한 뒤 붙입니다(누를 수 있는 범위가 카드 크기와 맞게).
            return bubble;
        }

        /// <summary>불만 문장 길이에 맞춰 상태 버튼 위치와 카드 높이를 한 번 정합니다.</summary>
        private void LayoutCard()
        {
            if (window == null || messageText == null) return;

            float inner = CardWidth - CardPad * 2f;
            float messageHeight = Mathf.Ceil(messageText.GetPreferredValues(messageText.text, inner, 0f).y);
            messageText.rectTransform.sizeDelta = new Vector2(inner, messageHeight);

            float stateTop = MessageTop + messageHeight + 12f;
            RectTransform chipRect = stateChip.rectTransform;
            chipRect.anchoredPosition = new Vector2(chipRect.anchoredPosition.x, -stateTop);

            float height = stateTop + StateHeight + CardPad;
            window.SetHeight(height);
            if (touchCollider != null) touchCollider.size = new Vector3(CardWidth, height + 28f, 20f);
        }

        /// <summary>
        /// 말풍선을 특정 불만과 연결하고 터치 버튼 이벤트를 등록합니다.
        /// overridePosition을 주면 (예: 테이블 현황 패널의 Y/Z에 맞춘 위치)
        /// localOffset 대신 그 위치를 그대로 사용합니다.
        /// </summary>
        public void Initialize(
            ComplaintInstance targetComplaint,
            Vector3? overridePosition = null
        )
        {
            complaint = targetComplaint;

            transform.localPosition = overridePosition ?? localOffset;

            if (messageText != null)
            {
                // 문장 단위로 줄을 바꿉니다("언제 / 나오나요?" 처럼 끊기지 않게).
                messageText.text = SpeechText.Format(complaint.Message);
            }

            LayoutCard();

            // 레이와 손가락 누르기 모두 Meta Interaction SDK 가 맡습니다(2026-11-23). 예전에는 손가락을
            // RuntimeComplaintTouch(충돌체)로만 받아서 핸드트래킹으로 눌리지 않았습니다. 두 번 눌려도 접수는 한 번입니다.
            if (window != null)
            {
                // 여백 40px(약 13cm): 멀리서 레이로 겨눌 때 카드 가장자리를 살짝 벗어나도 눌리게 합니다.
                IsdkCanvasInput.Attach(window.Canvas, 40f, enablePoke: true);
            }

            if (touchButton != null)
            {
                touchButton.onClick.RemoveListener(
                    AcceptComplaint
                );
                touchButton.onClick.AddListener(
                    AcceptComplaint
                );
                AudioManager.BindButtonClick(touchButton);
            }

            RefreshVisuals();
        }

        /// <summary>
        /// 테이블 현황 패널처럼 방향은 고정한 채 시간과 상태 문구만 갱신합니다.
        /// </summary>
        private void LateUpdate()
        {
            if (complaint == null)
            {
                return;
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

        /// <summary>돌발상황 대응 성공을 초록색으로 2초 동안 보여준 뒤 말풍선을 없앴음.</summary>
        public void ShowMissionSuccess()
        {
            successVisualActive = true;
            if (window != null)
            {
                window.SetRole(surface, HudTheme.Role.GoodFill);
                window.SetRole(messageText, HudTheme.Role.OnGood);
                window.SetRole(stateChip, HudTheme.Role.OnGood);
                window.SetRole(stateText, HudTheme.Role.GoodFill);
            }
            else
            {
                Image background = GetComponent<Image>();
                if (background != null)
                {
                    background.color = new Color(0.25f, 0.85f, 0.38f, 0.98f);
                }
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

            // 초가 바뀔 때만 시간 글자를 다시 만듭니다(예전에는 매 프레임 새로 만들었음).
            int seconds = Mathf.Max(0, Mathf.CeilToInt(complaint.RemainingTime));
            if (timerText != null && seconds != shownSeconds)
            {
                shownSeconds = seconds;
                timerText.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }

            int status = (int)complaint.Status;
            if (stateText != null && status != shownStatus)
            {
                shownStatus = status;
                HudTheme.Role fill = HudTheme.Role.AccentFill;
                HudTheme.Role text = HudTheme.Role.OnAccent;
                switch (complaint.Status)
                {
                    case ComplaintStatus.WaitingForTouch:
                        stateText.text = "터치해서 확인";
                        break;

                    case ComplaintStatus.Accepted:
                        stateText.text = "해결 진행 중";
                        fill = HudTheme.Role.WarnFill;
                        text = HudTheme.Role.OnWarn;
                        break;

                    case ComplaintStatus.Resolved:
                        stateText.text = "해결 완료";
                        fill = HudTheme.Role.GoodFill;
                        text = HudTheme.Role.OnGood;
                        break;

                    case ComplaintStatus.Failed:
                        stateText.text = "응대 시간 초과";
                        fill = HudTheme.Role.DangerFill;
                        text = HudTheme.Role.OnDanger;
                        break;
                }

                if (window != null)
                {
                    window.SetRole(stateChip, fill);
                    window.SetRole(stateText, text);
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
