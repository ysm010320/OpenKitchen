using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 주방(전체 패스스루) 주문 내역판의 새 디자인입니다(2026-11-19, 첫 시안).
    /// 줄마다 번호 배지, 메뉴, 남은 시간 칩, "내보내기" 버튼, 줄어드는 시간 막대.
    /// 시간이 촉박하면 줄·칩·막대가 빨개지고, 내보낸 알림은 아래 초록 칩으로 뜹니다.
    /// 밝게/어둡게 화면 모드를 따라가고, 모든 오브젝트가 UI 레이어라 주방 안에서 보입니다.
    /// 위치는 StatusWindows 가 몸을 따라가게 놓습니다(주방 안에서 운영 현황 자리, 왼쪽).
    /// </summary>
    public sealed class KitchenOrderBoard
    {
        private const float Width = 440f;
        private const float Pad = 16f;
        private const float RowHeight = 56f;
        private const float RowGap = 6f;
        private const float ToastHeight = 30f;

        private sealed class Row
        {
            public RectTransform root;
            public Image background;
            public TextMeshProUGUI badge;
            public TextMeshProUGUI menu;
            public Image timeChip;
            public TextMeshProUGUI timeText;
            public RectTransform track;
            public Image fill;
            public bool late;
        }

        private readonly HudWindow window;
        private readonly TextMeshProUGUI countText;
        private readonly TextMeshProUGUI emptyText;
        private readonly Image toastChip;
        private readonly TextMeshProUGUI toastText;
        private readonly List<Row> rows = new List<Row>();
        private int shownRows = -1;
        private bool toastShown = true;

        public GameObject GameObject => window.gameObject;
        public HudWindow Window => window;

        public KitchenOrderBoard(int rowCount, Action<int> onSend)
        {
            window = HudWindow.Create("KitchenTicketBoard", new Vector2(Width, 200f), pivotTop: true);
            RectTransform panel = window.Content;
            float inner = Width - Pad * 2f;

            window.AddText(panel, new Rect(Pad, 12f, 240f, 34f), "주문 내역", 22f, HudTheme.Role.Title,
                TextAlignmentOptions.MidlineLeft, true);
            Image countChip = window.AddImage(panel, new Rect(Width - Pad - 64f, 15f, 64f, 28f), HudTheme.Role.Row, 14);
            countText = window.AddText(countChip.rectTransform, new Rect(0f, 0f, 64f, 28f), "0건", 14f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center, true);

            for (int i = 0; i < rowCount; i++)
            {
                int index = i;
                Row row = new Row();
                row.background = window.AddImage(panel, new Rect(Pad, 58f, inner, RowHeight), HudTheme.Role.Row, 12);
                row.background.name = "OrderRow";
                row.root = row.background.rectTransform;

                Image badge = window.AddImage(row.root, new Rect(8f, 12f, 46f, 26f), HudTheme.Role.InfoFill, 8);
                row.badge = window.AddText(badge.rectTransform, new Rect(0f, 0f, 46f, 26f), "", 14f,
                    HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);
                row.menu = window.AddText(row.root, new Rect(62f, 6f, inner - 62f - 170f, 38f), "", 15f,
                    HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft);
                row.menu.textWrappingMode = TextWrappingModes.NoWrap;
                row.menu.overflowMode = TextOverflowModes.Ellipsis;

                row.timeChip = window.AddImage(row.root, new Rect(inner - 170f, 13f, 62f, 24f), HudTheme.Role.Surface, 12);
                row.timeText = window.AddText(row.timeChip.rectTransform, new Rect(0f, 0f, 62f, 24f), "", 13f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.Center, true);

                window.AddButton(row.root, new Rect(inner - 100f, 9f, 92f, 32f), "내보내기", 14f,
                    HudTheme.Role.AccentFill, HudTheme.Role.OnAccent, 16, () => onSend(index));

                row.track = window.AddImage(row.root, new Rect(8f, RowHeight - 9f, inner - 16f, 3f),
                    HudTheme.Role.Line, 2).rectTransform;
                row.fill = window.AddImage(row.track, new Rect(0f, 0f, inner - 16f, 3f), HudTheme.Role.Number, 2);

                row.root.gameObject.SetActive(false);
                rows.Add(row);
            }

            emptyText = window.AddText(panel, new Rect(Pad, 58f, inner, 34f), "들어온 주문이 없어요", 15f,
                HudTheme.Role.TextSub, TextAlignmentOptions.Center);

            toastChip = window.AddImage(panel, new Rect(Pad + 30f, 58f, inner - 60f, ToastHeight), HudTheme.Role.GoodFill, 15);
            toastText = window.AddText(toastChip.rectTransform, new Rect(8f, 0f, inner - 76f, ToastHeight), "", 14f,
                HudTheme.Role.OnGood, TextAlignmentOptions.Center, true);
            toastText.textWrappingMode = TextWrappingModes.NoWrap;
            toastText.overflowMode = TextOverflowModes.Ellipsis;

            window.AttachInput();
            SetToast(null);
            SetCount(0);
        }

        public void SetActive(bool active)
        {
            if (window.gameObject.activeSelf != active) window.gameObject.SetActive(active);
        }

        /// <summary>보이는 줄 수와 건수를 정하고 창 높이를 맞춥니다.</summary>
        public void SetCount(int count)
        {
            int shown = Mathf.Min(count, rows.Count);
            SetText(countText, $"{count}건");
            if (shown == shownRows) return;
            shownRows = shown;
            for (int i = 0; i < rows.Count; i++) rows[i].root.gameObject.SetActive(i < shown);
            emptyText.gameObject.SetActive(shown == 0);
            Layout();
        }

        /// <summary>줄 하나의 내용을 넣습니다. remaining 은 남은 시간 비율(0~1)입니다.</summary>
        public void SetRow(int index, int tableId, string menu, string time, float remaining, bool late)
        {
            Row row = rows[index];
            SetText(row.badge, $"{tableId}번");
            SetText(row.menu, menu);
            SetText(row.timeText, time);
            float width = row.track.sizeDelta.x * Mathf.Clamp01(remaining);
            row.fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(3f, width), row.fill.rectTransform.sizeDelta.y);

            if (row.late == late) return;
            row.late = late;
            window.SetRole(row.background, late ? HudTheme.Role.DangerFill : HudTheme.Role.Row);
            // 촉박하면 시간 칩을 진한 빨강(위험 글자색을 바탕으로)으로 뒤집어 눈에 띄게 합니다.
            window.SetRole(row.timeChip, late ? HudTheme.Role.OnDanger : HudTheme.Role.Surface);
            window.SetRole(row.timeText, late ? HudTheme.Role.DangerFill : HudTheme.Role.TextSub);
            window.SetRole(row.fill, late ? HudTheme.Role.OnDanger : HudTheme.Role.Number);
        }

        /// <summary>알림(예: "3번 테이블 음식을 내보냈어요")을 띄웁니다. null 이나 빈 글이면 숨깁니다.</summary>
        public void SetToast(string message)
        {
            bool show = !string.IsNullOrEmpty(message);
            if (show) SetText(toastText, message);
            if (show == toastShown) return;
            toastShown = show;
            toastChip.gameObject.SetActive(show);
            Layout();
        }

        private void Layout()
        {
            float y = 58f;
            int shown = Mathf.Max(0, shownRows);
            for (int i = 0; i < shown; i++)
            {
                rows[i].root.anchoredPosition = new Vector2(Pad, -y);
                y += RowHeight + RowGap;
            }

            if (shown == 0) y += 34f + RowGap;
            if (toastShown)
            {
                toastChip.rectTransform.anchoredPosition = new Vector2(toastChip.rectTransform.anchoredPosition.x, -(y + 2f));
                y += ToastHeight + RowGap + 2f;
            }

            window.SetHeight(y - RowGap + Pad);
        }

        private static void SetText(TMP_Text label, string value)
        {
            if (label.text != value) label.text = value;
        }
    }

    /// <summary>
    /// "주방 들어가기 / 나가기" 버튼의 새 디자인입니다(2026-11-19). 둥근 알약 모양 창 전체가 버튼이고,
    /// 왼쪽에 컨트롤러 A 아이콘, 가운데 제목과 대기 주문 줄, 오른쪽에 대기 건수 칩이 있습니다.
    /// </summary>
    public sealed class KitchenPromptButton
    {
        private const float Width = 300f;
        private const float Height = 64f;

        private readonly HudWindow window;
        private readonly TextMeshProUGUI title;
        private readonly TextMeshProUGUI sub;
        private readonly Image countChip;
        private readonly TextMeshProUGUI countText;

        public GameObject GameObject => window.gameObject;

        public KitchenPromptButton(Action onPress)
        {
            window = HudWindow.Create("KitchenPrompt", new Vector2(Width, Height));
            window.SetMoveBarVisible(false);
            RectTransform panel = window.Content;
            // 창 바탕을 알약 모양으로 다시 둥글게 하고, 바탕 전체를 버튼으로 씁니다.
            Image face = panel.GetComponent<Image>();
            WizardSkin.MakeRounded(face, (int)(Height / 2f));
            Button button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            WizardSkin.TintTransition(button);
            button.onClick.AddListener(() => onPress());

            window.AddIcon(panel, new Rect(18f, 15f, 30f, 34f), ControllerIcons.Button.A, HudTheme.Role.TextSub);
            title = window.AddText(panel, new Rect(60f, 8f, Width - 60f - 64f, 28f), "주방 들어가기", 18f,
                HudTheme.Role.Title, TextAlignmentOptions.MidlineLeft, true);
            sub = window.AddText(panel, new Rect(60f, 34f, Width - 60f - 64f, 20f), "", 13f,
                HudTheme.Role.TextSub, TextAlignmentOptions.MidlineLeft);
            countChip = window.AddImage(panel, new Rect(Width - 18f - 36f, 18f, 36f, 28f), HudTheme.Role.WarnFill, 14);
            countText = window.AddText(countChip.rectTransform, new Rect(0f, 0f, 36f, 28f), "", 14f,
                HudTheme.Role.OnWarn, TextAlignmentOptions.Center, true);

            window.AttachInput();
        }

        public void SetActive(bool active)
        {
            if (window.gameObject.activeSelf != active) window.gameObject.SetActive(active);
        }

        /// <summary>제목과 대기 주문 수를 넣습니다. pending 이 0 이하이면 대기 줄과 칩을 숨깁니다.</summary>
        public void Set(string label, int pending)
        {
            if (title.text != label) title.text = label;
            bool hasPending = pending > 0;
            string subText = hasPending ? $"대기 주문 {pending}건" : "";
            if (sub.text != subText) sub.text = subText;
            if (countChip.gameObject.activeSelf != hasPending) countChip.gameObject.SetActive(hasPending);
            if (hasPending && countText.text != pending.ToString()) countText.text = pending.ToString();

            // 대기 줄이 없으면 제목을 가운데 높이로 내립니다.
            title.rectTransform.anchoredPosition = new Vector2(60f, hasPending ? -8f : -18f);
        }
    }
}
