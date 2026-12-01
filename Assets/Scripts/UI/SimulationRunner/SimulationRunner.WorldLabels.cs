using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 월드에 뜨는 UI(손님 대사, 테이블 주문 현황, 주문 버튼)를 벽·손님·테이블에 가려지지 않게
    /// 맨 위에 그리는 재질을 만듭니다(2026-11-23). 같은 재질을 모두 함께 써서 그리기 호출을 늘리지 않습니다.
    /// </summary>
    internal static class WorldUiOverlay
    {
        private const string OverlaySuffix = " (Overlay)";
        private static readonly int ZTestId = Shader.PropertyToID("unity_GUIZTestMode");
        private static readonly Dictionary<Material, Material> TextMaterials = new Dictionary<Material, Material>();
        private static Material uiMaterial;

        private static Material UiMaterial
        {
            get
            {
                if (uiMaterial == null)
                {
                    uiMaterial = new Material(Canvas.GetDefaultCanvasMaterial());
                    uiMaterial.name = "WorldUi" + OverlaySuffix;
                    uiMaterial.SetInt(ZTestId, (int)CompareFunction.Always);
                }
                return uiMaterial;
            }
        }

        /// <summary>root 아래 모든 그래픽을 가려지지 않는 재질로 바꿉니다. 다 만든 뒤 한 번 부릅니다.</summary>
        public static void Apply(GameObject root)
        {
            foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TextMeshProUGUI text)
                {
                    Material overlay = TextMaterial(text.fontSharedMaterial);
                    if (overlay != null) text.fontSharedMaterial = overlay;
                }
                else
                {
                    graphic.material = UiMaterial;
                }
            }
        }

        private static Material TextMaterial(Material source)
        {
            if (source == null) return null;
            if (source.name.EndsWith(OverlaySuffix)) return source;
            if (TextMaterials.TryGetValue(source, out Material cached) && cached != null) return cached;

            Material overlay = new Material(source);
            overlay.name = source.name + OverlaySuffix;
            overlay.SetInt(ZTestId, (int)CompareFunction.Always);
            TextMaterials[source] = overlay;
            return overlay;
        }

        public static void SetLayerRecursive(Transform target, int layer)
        {
            target.gameObject.layer = layer;
            foreach (Transform child in target) SetLayerRecursive(child, layer);
        }
    }

    /// <summary>
    /// 월드 UI(주문 현황 패널, 손님·불만 말풍선)가 항상 플레이어 쪽을 보게 수평으로 돌립니다(2026-11-23).
    /// 회전만 바꾸고 글자는 다시 만들지 않으며, 0.5도 넘게 차이 날 때만 돌립니다.
    /// follow 를 주면 그 대상(주문 패널) 오른쪽에 붙어서 같은 방향으로 돕니다(불만 말풍선).
    /// </summary>
    public sealed class WorldBillboard : MonoBehaviour
    {
        public Transform follow;
        public float followRight;
        public float followUp;

        private void LateUpdate()
        {
            Camera viewer = Camera.main;
            if (viewer == null) return;
            Vector3 eye = viewer.transform.position;

            if (follow != null)
            {
                if (!follow.gameObject.activeInHierarchy) return;
                Quaternion followRotation = FacingRotation(follow.position, eye, follow.rotation);
                transform.SetPositionAndRotation(
                    follow.position + followRotation * Vector3.right * followRight + Vector3.up * followUp,
                    followRotation);
                return;
            }

            Quaternion target = FacingRotation(transform.position, eye, transform.rotation);
            if (Quaternion.Angle(transform.rotation, target) > 0.5f) transform.rotation = target;
        }

        private static Quaternion FacingRotation(Vector3 position, Vector3 eye, Quaternion fallback)
        {
            Vector3 direction = position - eye;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : fallback;
        }
    }

    /// <summary>
    /// 말풍선 대사의 줄바꿈을 문장 단위로 맞춥니다(2026-11-23).
    /// "음식이 너무 늦게 나와요! 언제 나오나요?" 처럼 폭에 맞춰 아무 데서나 끊기면 "언제 / 나오나요?" 로 갈라지므로,
    /// 문장이 끝나는 곳(! ? . ~ 뒤 띄어쓰기)에서 먼저 줄을 바꿉니다.
    /// </summary>
    internal static class SpeechText
    {
        public static string Format(string line)
        {
            if (string.IsNullOrEmpty(line)) return line ?? "";

            System.Text.StringBuilder builder = new System.Text.StringBuilder(line.Length + 4);
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                builder.Append(c);

                bool sentenceEnd = c == '!' || c == '?' || c == '.' || c == '~';
                if (!sentenceEnd || i + 1 >= line.Length || line[i + 1] != ' ') continue;

                int next = i + 1;
                while (next < line.Length && line[next] == ' ') next++;
                if (next >= line.Length) break;

                builder.Append('\n');
                i = next - 1;
            }
            return builder.ToString();
        }
    }

    /// <summary>
    /// 손님 대사 말풍선과 테이블 주문 현황 패널을 1인칭 HUD 창(운영 현황 등)과 같은 디자인으로 만듭니다(2026-11-23).
    /// - 글꼴·색: HudWindow(HiKR, HudTheme 밝게/어둡게)
    /// - 가려지지 않음: WorldUiOverlay
    /// - 고정 표시: 뜨는 순간 한 번만 카메라 쪽으로 돌리고, 매 프레임 돌리거나 글자를 다시 만들지 않습니다.
    /// </summary>
    public partial class SimulationRunner
    {
        // 손님 말풍선(캔버스 픽셀 기준). 0.005 배율이라 360px 가 1.8m 입니다.
        private const float GuestBubbleWidth = 360f;
        private const float GuestBubbleScale = 0.005f;
        private const float GuestBubblePad = 20f;
        private const float GuestBubbleBodyTop = 60f;
        private const float GuestBubbleBodySize = 28f;
        private const float GuestBubbleSpeakerWidth = 72f;
        // 대사가 아주 짧아도 이 폭(px)보다는 좁아지지 않게 합니다.
        private const float GuestBubbleMinBodyWidth = 120f;

        // 테이블 주문 현황 패널. 0.0033 배율이라 320px 가 약 1.06m 로 예전 패널과 비슷합니다.
        private const float OrderPanelWidth = 320f;
        private const float OrderPanelScale = 0.0033f;
        private const float OrderPanelPad = 16f;
        private const float OrderPanelSummaryTop = 58f;
        private const float OrderPanelTrackHeight = 8f;
        private const float OrderPanelPercentWidth = 56f;

        private static readonly string[] OrderPanelStateNames = { "조리 대기", "조리 중", "서빙 대기", "식사 중", "완료" };
        private static readonly HudTheme.Role[] OrderPanelChipFills =
        {
            HudTheme.Role.Row, HudTheme.Role.InfoFill, HudTheme.Role.WarnFill, HudTheme.Role.GoodFill, HudTheme.Role.Row
        };
        private static readonly HudTheme.Role[] OrderPanelChipTexts =
        {
            HudTheme.Role.TextSub, HudTheme.Role.OnInfo, HudTheme.Role.OnWarn, HudTheme.Role.OnGood, HudTheme.Role.TextSub
        };
        private static readonly Color OrderPanelDelayedLight = new Color(0.969f, 0.757f, 0.757f, 0.97f);
        private static readonly Color OrderPanelDelayedFill = new Color(0.886f, 0.294f, 0.290f, 1f);

        private sealed class TableOrderPanelUi
        {
            public HudWindow window;
            public Image surface;
            public Image chip;
            public TextMeshProUGUI chipText;
            public TextMeshProUGUI summary;
            public TextMeshProUGUI percent;
            public RectTransform track;
            public RectTransform fill;
            public Image fillImage;
            public float trackWidth;
            public int state = -1;
            public int percentValue = -1;
            public int delayStep = -1;
        }

        private readonly Dictionary<int, TableOrderPanelUi> tableOrderPanelUis = new Dictionary<int, TableOrderPanelUi>();

        /// <summary>손님 말풍선 한 개의 구성 요소입니다.</summary>
        private sealed class GuestBubbleUi
        {
            public HudWindow window;
            public Image chip;
            public TextMeshProUGUI speaker;
            public TextMeshProUGUI body;
            public RectTransform tail;
            public BoxCollider collider;
            public WorldBillboard billboard;
        }

        private GuestBubbleUi guestBubble;

        /// <summary>뜨는 순간에 한 번만 카메라 쪽(수평)으로 돌립니다.</summary>
        private static void FaceCameraOnce(Transform target)
        {
            Camera viewer = Camera.main;
            if (viewer == null || target == null) return;

            Vector3 direction = target.position - viewer.transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f) target.rotation = Quaternion.LookRotation(direction);
        }

        // ───────────── 손님 말풍선 ─────────────

        /// <summary>
        /// 손님 머리 위 말풍선을 만듭니다(게임 대화창 모양: 이름표 + 대사 + 손님을 가리키는 아래 꼬리).
        /// 기준점이 아래쪽이라 글이 길어지면 위로 늘어납니다.
        /// </summary>
        private GuestBubbleUi BuildGuestBubble(Transform guest)
        {
            HudWindow window = HudWindow.Create("GuestSubtitleCanvas", new Vector2(GuestBubbleWidth, 120f));
            window.SetMoveBarVisible(false);
            window.Canvas.sortingOrder = 200;

            RectTransform root = (RectTransform)window.transform;
            root.pivot = new Vector2(0.5f, 0f);
            root.SetParent(guest, false);
            root.localPosition = new Vector3(0f, guestSubtitleLocalHeight, 0f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * GuestBubbleScale;

            GuestBubbleUi ui = new GuestBubbleUi { window = window };

            // 말풍선 꼬리: 카드 아래 가운데에서 손님 쪽으로 내려가는 마름모. 카드보다 먼저 그려서 카드 밑에 깔립니다.
            Image tail = window.AddImage(root, new Rect(0f, 0f, 30f, 30f), HudTheme.Role.Surface, 4);
            tail.name = "Tail";
            tail.raycastTarget = false;
            ui.tail = tail.rectTransform;
            ui.tail.pivot = new Vector2(0.5f, 0.5f);
            ui.tail.localRotation = Quaternion.Euler(0f, 0f, 45f);
            ui.tail.SetSiblingIndex(0);

            ui.chip = window.AddImage(window.Content,
                new Rect(GuestBubblePad, 18f, GuestBubbleSpeakerWidth, 30f), HudTheme.Role.InfoFill, 15);
            ui.speaker = window.AddText(ui.chip.rectTransform, new Rect(0f, 0f, GuestBubbleSpeakerWidth, 30f), "손님", 17f,
                HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);

            ui.body = window.AddText(window.Content,
                new Rect(GuestBubblePad, GuestBubbleBodyTop, GuestBubbleWidth - GuestBubblePad * 2f, 40f), "",
                GuestBubbleBodySize, HudTheme.Role.Text, TextAlignmentOptions.TopLeft);
            ui.body.lineSpacing = 6f;

            // 예전 말풍선처럼 기본 레이어에 둡니다(주방 전체 패스스루에서는 보이지 않게).
            WorldUiOverlay.SetLayerRecursive(root, 0);
            WorldUiOverlay.Apply(window.gameObject);
            ui.billboard = window.gameObject.AddComponent<WorldBillboard>();
            return ui;
        }

        /// <summary>
        /// 이름표·대사 길이에 맞춰 말풍선을 한 번 배치합니다. 대사는 문장 단위로 줄을 바꿉니다.
        /// 반환값은 카드 높이(px)입니다.
        /// </summary>
        private static float LayoutGuestBubble(GuestBubbleUi ui, string speaker, string text)
        {
            if (ui.speaker.text != speaker) ui.speaker.text = speaker;
            float chipWidth = Mathf.Ceil(ui.speaker.GetPreferredValues(speaker).x) + 28f;
            ui.chip.rectTransform.sizeDelta = new Vector2(chipWidth, 30f);
            ui.speaker.rectTransform.sizeDelta = new Vector2(chipWidth, 30f);

            // 폭을 대사 길이에 맞춥니다(2026-11-23). 가장 긴 줄 폭(최대 360px 에서 줄바꿈)과 이름표 폭 중 큰 쪽 + 여백.
            // 예전에는 "오래걸리네.." 같은 짧은 대사도 늘 360px(1.8m) 폭이라 말풍선이 쓸데없이 길었습니다.
            string line = SpeechText.Format(text);
            ui.body.text = line;
            float maxBodyWidth = GuestBubbleWidth - GuestBubblePad * 2f;
            float lineWidth = Mathf.Ceil(ui.body.GetPreferredValues(line).x) + 4f;
            float bodyWidth = Mathf.Clamp(Mathf.Max(lineWidth, chipWidth), GuestBubbleMinBodyWidth, maxBodyWidth);
            float width = bodyWidth + GuestBubblePad * 2f;

            float bodyHeight = Mathf.Ceil(ui.body.GetPreferredValues(line, bodyWidth, 0f).y);
            ui.body.rectTransform.sizeDelta = new Vector2(bodyWidth, bodyHeight);

            RectTransform root = (RectTransform)ui.window.transform;
            root.sizeDelta = new Vector2(width, root.sizeDelta.y);
            ui.window.Content.sizeDelta = new Vector2(width, ui.window.Content.sizeDelta.y);

            float height = GuestBubbleBodyTop + bodyHeight + GuestBubblePad;
            ui.window.SetHeight(height);
            root.sizeDelta = new Vector2(width, height + 28f);
            ui.tail.anchoredPosition = new Vector2(width * 0.5f, -height);

            if (ui.collider != null)
            {
                float total = height + 28f;
                ui.collider.size = new Vector3(width, total, 5f);
                ui.collider.center = new Vector3(0f, total * 0.5f, 0f);
            }
            return height;
        }

        // 지금 대사를 말하고 있는 손님의 테이블 번호(없으면 -1). 이 테이블의 주문 현황 패널은 대사가 끝날 때까지 숨깁니다.
        private int guestSpeakingTableId = -1;

        /// <summary>
        /// 대사 말풍선은 손님 머리 위에 띄웁니다(2026-11-23). 같은 테이블의 주문 현황 패널은 대사가 떠 있는 동안 숨겼다가
        /// 대사가 끝나면 그 자리에 뜹니다(대사 → 패널 순서, 둘이 겹치지 않음). UpdateTableOrderPanels 에서 처리합니다.
        /// </summary>
        private void PlaceGuestBubble(GuestBubbleUi ui, float cardHeight)
        {
            if (ui.billboard != null) ui.billboard.follow = null;
            ui.window.transform.localPosition = new Vector3(0f, guestSubtitleLocalHeight, 0f);

            TestGuest guest = ui.window.GetComponentInParent<TestGuest>();
            guestSpeakingTableId = guest != null && tables.ContainsKey(guest.currentTableId) ? guest.currentTableId : -1;
        }

        /// <summary>대사가 떠 있으면 그 손님의 테이블 번호, 아니면 -1 입니다(말풍선이 다른 코드에서 지워져도 맞게 매번 확인).</summary>
        private int CurrentSpeakingTableId =>
            guestCanvasObj != null && guestCanvasObj.activeSelf ? guestSpeakingTableId : -1;

        /// <summary>말하는 손님의 이름표 글자입니다. 앉은 테이블을 알면 "3번 테이블 손님" 처럼 붙입니다.</summary>
        private string GetGuestSpeakerName(string speaker)
        {
            if (speaker != "손님" || guestCanvasObj == null) return speaker;
            TestGuest guest = guestCanvasObj.GetComponentInParent<TestGuest>();
            if (guest != null && tables.ContainsKey(guest.currentTableId)) return $"{guest.currentTableId}번 테이블 손님";
            return speaker;
        }

        /// <summary>"손님: 대사" 를 말한 사람과 대사로 나눕니다.</summary>
        private static void SplitSpeaker(string text, out string speaker, out string line)
        {
            speaker = "손님";
            line = text ?? "";
            int colon = line.IndexOf(": ", System.StringComparison.Ordinal);
            if (colon > 0 && colon <= 6)
            {
                speaker = line.Substring(0, colon);
                line = line.Substring(colon + 2);
            }
        }

        /// <summary>
        /// 손님 머리 위 말풍선을 이 손님에게 붙입니다. 이미 있으면 새로 만들지 않고 옮겨서 다시 씁니다.
        /// 대사를 넣기 전까지는 숨겨 둡니다(ShowGuestSubtitle 에서 보임).
        /// </summary>
        private void CreateGuestSubtitleUI(Transform guestTransform)
        {
            if (guestTransform == null) return;

            if (guestCanvasObj == null || guestBubble == null || guestBubble.window == null)
            {
                if (guestCanvasObj != null) Destroy(guestCanvasObj);

                guestBubble = BuildGuestBubble(guestTransform);
                guestCanvasObj = guestBubble.window.gameObject;
                guestSubtitleText = guestBubble.body;

                guestBubble.collider = guestCanvasObj.AddComponent<BoxCollider>();
                guestBubble.collider.isTrigger = true;
                TouchAdvanceTrigger trigger = guestCanvasObj.AddComponent<TouchAdvanceTrigger>();
                trigger.runner = this;
            }
            else
            {
                Transform root = guestCanvasObj.transform;
                root.SetParent(guestTransform, false);
                root.localPosition = new Vector3(0f, guestSubtitleLocalHeight, 0f);
                root.localScale = Vector3.one * GuestBubbleScale;
            }

            guestCanvasObj.SetActive(false);
        }

        /// <summary>손님 말풍선에 대사를 넣고 띄웁니다. 높이·방향은 여기서 한 번만 정합니다.</summary>
        private void ShowGuestSubtitle(string text)
        {
            if (guestCanvasObj == null || guestBubble == null || guestBubble.window == null) return;

            SplitSpeaker(text, out string speaker, out string line);
            float height = LayoutGuestBubble(guestBubble, GetGuestSpeakerName(speaker), line);
            PlaceGuestBubble(guestBubble, height);

            guestCanvasObj.SetActive(true);
            FaceCameraOnce(guestCanvasObj.transform);
        }

        /// <summary>손님 말풍선을 숨깁니다(지우지 않고 다음 대사 때 다시 씁니다).</summary>
        private void HideGuestSubtitle()
        {
            if (guestCanvasObj != null) guestCanvasObj.SetActive(false);
        }

        // ───────────── 시야 앞 안내 자막 ─────────────

        private enum SubtitleTone { Info, Danger }

        // 카메라 1.5m 앞. 0.0022 배율이라 440px 가 약 0.97m 입니다(양옆 HUD 창과 겹치지 않는 폭).
        private const float SubtitleWidth = 440f;
        private const float SubtitleScale = 0.0022f;
        private const float SubtitleChipWidth = 84f;
        private const float SubtitleLocalHeight = -0.22f;
        // 음식을 집거나 쟁반에 담을 때 뜨는 "○○: N번 테이블 주문입니다." 안내를 보여 주는 시간(초).
        private const float PickupHintSeconds = 1.5f;
        private const float SubtitleTextLeft = 20f + SubtitleChipWidth + 14f;

        private HudWindow subtitleWindow;
        private Image subtitleChip;
        private TextMeshProUGUI subtitleChipText;
        private BoxCollider subtitleCollider;
        private SubtitleTone subtitleTone = SubtitleTone.Info;

        /// <summary>
        /// 시야 앞에 뜨는 안내 자막("N번 테이블 주문입니다", "서빙 실패" 등)을 HUD 카드로 만듭니다.
        /// 왼쪽 칩(안내/실패) + 문장. 처음에는 숨겨 둡니다.
        /// </summary>
        private void CreateSubtitleUI()
        {
            if (subtitleWindow != null) return;

            subtitleWindow = HudWindow.Create("SubtitleCanvas", new Vector2(SubtitleWidth, 72f));
            subtitleWindow.SetMoveBarVisible(false);
            subtitleWindow.Canvas.sortingOrder = 650;

            Transform root = subtitleWindow.transform;
            if (Camera.main != null) root.SetParent(Camera.main.transform, false);
            // 씬 값(staffSubtitleLocalHeight, -0.5m)은 아래쪽 HUD 창(운영 현황 등)과 겹쳐서 눈높이 쪽으로 올렸습니다(2026-11-23).
            root.localPosition = new Vector3(0f, SubtitleLocalHeight, 1.5f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * SubtitleScale;

            subtitleChip = subtitleWindow.AddImage(subtitleWindow.Content, new Rect(20f, 20f, SubtitleChipWidth, 32f),
                HudTheme.Role.InfoFill, 16);
            subtitleChipText = subtitleWindow.AddText(subtitleChip.rectTransform, new Rect(0f, 0f, SubtitleChipWidth, 32f),
                "안내", 17f, HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);

            subtitleText = subtitleWindow.AddText(subtitleWindow.Content,
                new Rect(SubtitleTextLeft, 0f, SubtitleWidth - SubtitleTextLeft - 20f, 72f), "", 24f,
                HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft);
            subtitleText.richText = true;

            subtitleCollider = subtitleWindow.gameObject.AddComponent<BoxCollider>();
            subtitleCollider.isTrigger = true;
            TouchAdvanceTrigger trigger = subtitleWindow.gameObject.AddComponent<TouchAdvanceTrigger>();
            trigger.runner = this;

            // 주방(전체 패스스루)에서도 보이도록 HUD 창처럼 UI 레이어에 둡니다. 가까운 물체에 가려지지 않게 합니다.
            WorldUiOverlay.Apply(subtitleWindow.gameObject);
            subtitleWindow.gameObject.SetActive(false);
        }

        /// <summary>안내 자막을 띄웁니다. 문장 길이에 맞춰 높이를 한 번만 정합니다.</summary>
        private void ShowSubtitle(string text, SubtitleTone tone = SubtitleTone.Info)
        {
            if (subtitleWindow == null || subtitleText == null) return;

            if (subtitleTone != tone || subtitleChipText.text.Length == 0)
            {
                subtitleTone = tone;
                bool danger = tone == SubtitleTone.Danger;
                subtitleWindow.SetRole(subtitleChip, danger ? HudTheme.Role.DangerFill : HudTheme.Role.InfoFill);
                subtitleWindow.SetRole(subtitleChipText, danger ? HudTheme.Role.OnDanger : HudTheme.Role.OnInfo);
                subtitleChipText.text = danger ? "실패" : "안내";
            }

            float textWidth = SubtitleWidth - SubtitleTextLeft - 20f;
            subtitleText.text = text;
            float textHeight = Mathf.Ceil(subtitleText.GetPreferredValues(text, textWidth, 0f).y);
            float height = Mathf.Max(72f, textHeight + 32f);
            subtitleText.rectTransform.sizeDelta = new Vector2(textWidth, height);
            RectTransform chipRect = subtitleChip.rectTransform;
            chipRect.anchoredPosition = new Vector2(chipRect.anchoredPosition.x, -(height - 32f) * 0.5f);
            subtitleWindow.SetHeight(height);

            if (subtitleCollider != null) subtitleCollider.size = new Vector3(SubtitleWidth, height + 28f, 20f);
            subtitleWindow.gameObject.SetActive(true);
        }

        /// <summary>안내 자막을 숨깁니다(문장도 비워서, 같은 문장인지 비교하는 코드가 예전처럼 동작하게).</summary>
        private void HideSubtitle()
        {
            if (subtitleText != null) subtitleText.text = "";
            if (subtitleWindow != null) subtitleWindow.gameObject.SetActive(false);
        }

        // ───────────── 테이블 주문 현황 패널 ─────────────

        /// <summary>테이블 위 주문 현황 패널(번호 배지 + 상태 칩 + 메뉴 + 진행 막대)을 만듭니다.</summary>
        private void EnsureTableOrderPanel(int tableId)
        {
            if (tableOrderPanelObjects.ContainsKey(tableId)) return;

            HudWindow window = HudWindow.Create($"TableStatusPanel_{tableId}", new Vector2(OrderPanelWidth, 120f));
            window.SetMoveBarVisible(false);
            window.Canvas.sortingOrder = 120;

            Transform root = window.transform;
            root.SetParent(tables[tableId].transform, false);
            // 손님 머리 위로 너무 높아서 0.3m 내렸습니다(2026-11-23, 2.75 → 2.45).
            root.localPosition = new Vector3(0f, 2.45f, 0f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * OrderPanelScale;

            float inner = OrderPanelWidth - OrderPanelPad * 2f;
            TableOrderPanelUi ui = new TableOrderPanelUi { window = window };
            ui.surface = window.Content.GetComponent<Image>();

            Image badge = window.AddImage(window.Content, new Rect(OrderPanelPad, 16f, 70f, 30f), HudTheme.Role.InfoFill, 8);
            window.AddText(badge.rectTransform, new Rect(0f, 0f, 70f, 30f), $"{tableId}번", 18f,
                HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);

            ui.chip = window.AddImage(window.Content, new Rect(OrderPanelWidth - OrderPanelPad - 108f, 16f, 108f, 30f),
                HudTheme.Role.Row, 15);
            ui.chipText = window.AddText(ui.chip.rectTransform, new Rect(0f, 0f, 108f, 30f), "", 17f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center, true);

            ui.summary = window.AddText(window.Content, new Rect(OrderPanelPad, OrderPanelSummaryTop, inner, 30f), "", 22f,
                HudTheme.Role.Text, TextAlignmentOptions.TopLeft);

            ui.trackWidth = inner - OrderPanelPercentWidth;
            ui.track = window.AddImage(window.Content, new Rect(OrderPanelPad, 100f, ui.trackWidth, OrderPanelTrackHeight),
                HudTheme.Role.Line, 4).rectTransform;
            ui.fillImage = window.AddImage(ui.track, new Rect(0f, 0f, 0f, OrderPanelTrackHeight), HudTheme.Role.Number, 4);
            ui.fill = ui.fillImage.rectTransform;
            ui.percent = window.AddText(window.Content,
                new Rect(OrderPanelWidth - OrderPanelPad - OrderPanelPercentWidth, 93f, OrderPanelPercentWidth, 22f), "0%",
                16f, HudTheme.Role.TextSub, TextAlignmentOptions.MidlineRight, true);

            WorldUiOverlay.SetLayerRecursive(root, 0);
            WorldUiOverlay.Apply(window.gameObject);
            window.gameObject.AddComponent<WorldBillboard>();

            tableOrderPanelObjects[tableId] = window.gameObject;
            tableOrderPanelUis[tableId] = ui;
        }

        /// <summary>메뉴 글 높이에 맞춰 진행 막대·퍼센트 위치와 패널 높이를 정합니다.</summary>
        private static void LayoutTableOrderSummary(TableOrderPanelUi ui, string summary)
        {
            float inner = OrderPanelWidth - OrderPanelPad * 2f;
            ui.summary.text = summary;
            float summaryHeight = Mathf.Ceil(ui.summary.GetPreferredValues(summary, inner, 0f).y);
            ui.summary.rectTransform.sizeDelta = new Vector2(inner, summaryHeight);

            float trackTop = OrderPanelSummaryTop + summaryHeight + 14f;
            ui.track.anchoredPosition = new Vector2(OrderPanelPad, -trackTop);
            RectTransform percentRect = ui.percent.rectTransform;
            percentRect.anchoredPosition = new Vector2(percentRect.anchoredPosition.x, -(trackTop - 7f));

            ui.window.SetHeight(trackTop + OrderPanelTrackHeight + 18f);
        }

        /// <summary>
        /// 바뀐 값만 다시 그립니다. 상태가 바뀔 때만 메뉴 글·칩·높이·방향을 정하고,
        /// 진행률은 1% 단위, 지연 빨강은 5% 단위로만 갱신합니다.
        /// </summary>
        private void RefreshTableOrderPanel(TableOrderData order, int state, float progress, float delayRatio)
        {
            if (!tableOrderPanelUis.TryGetValue(order.tableId, out TableOrderPanelUi ui) || ui.window == null) return;

            if (ui.state != state)
            {
                // 방향은 처음 뜰 때 한 번만 정합니다. 옆에 붙는 불만 말풍선이 패널 방향을 그대로 따라 붙기 때문에
                // 나중에 패널만 돌리면 둘이 어긋납니다.
                if (ui.state < 0) FaceCameraOnce(ui.window.transform);
                ui.state = state;
                ui.window.SetRole(ui.chip, OrderPanelChipFills[state]);
                ui.window.SetRole(ui.chipText, OrderPanelChipTexts[state]);
                ui.chipText.text = OrderPanelStateNames[state];
                LayoutTableOrderSummary(ui, order.BuildSummary(true));
                ui.delayStep = -1;
            }

            int percentValue = Mathf.RoundToInt(Mathf.Clamp01(progress) * 100f);
            if (ui.percentValue != percentValue)
            {
                ui.percentValue = percentValue;
                ui.percent.text = percentValue + "%";
                ui.fill.sizeDelta = new Vector2(ui.trackWidth * percentValue / 100f, OrderPanelTrackHeight);
            }

            int delayStep = Mathf.RoundToInt(Mathf.Clamp01(delayRatio) * 20f);
            if (ui.delayStep != delayStep)
            {
                ui.delayStep = delayStep;
                float t = delayStep / 20f;
                Color delayedSurface = HudTheme.IsDark ? HudTheme.Get(HudTheme.Role.DangerFill) : OrderPanelDelayedLight;
                ui.surface.color = Color.Lerp(HudTheme.Get(HudTheme.Role.Surface), delayedSurface, t);
                ui.fillImage.color = Color.Lerp(HudTheme.Get(HudTheme.Role.Number), OrderPanelDelayedFill, t);
            }
        }
    }
}
