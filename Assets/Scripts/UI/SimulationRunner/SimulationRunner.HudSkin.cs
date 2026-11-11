using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 시뮬레이션 화면의 HUD 패널(운영 현황, 매출 현황, 그만하기, 키오스크 주문 현황, 주방 UI)을
    /// 블록 에디터 위저드와 같은 화이트 카드 + 블루 포인트 스킨으로 맞춥니다.
    /// 색은 WizardSkin 의 팔레트만 쓰고, 경고(실패, 임박)에만 빨강을 씁니다.
    /// </summary>
    public partial class SimulationRunner
    {
        private const int HudCardRadius = 22;
        private const int HudRowRadius = 16;
        private const int HudButtonRadius = 14;

        // 카드는 위저드 Surface(#F4F5F7)에 살짝 투명을 줘서 현실 영상 위에서도 부드럽게 보입니다.
        private static readonly Color HudSurface = new Color(244f / 255f, 245f / 255f, 247f / 255f, 0.97f);
        private static readonly Color HudWarningSurface = new Color(1f, 241f / 255f, 241f / 255f, 0.97f);
        private static readonly Color HudRowSurface = new Color(1f, 1f, 1f, 1f);
        private static readonly Color HudInk = WizardSkin.Ink;
        private static readonly Color HudInkSub = WizardSkin.InkSub;
        private static readonly Color HudMute = WizardSkin.Mute;
        private static readonly Color HudBlue = WizardSkin.Blue;
        private static readonly Color HudRed = WizardSkin.Red;

        /// <summary>패널 배경을 위저드 카드처럼 둥글고 은은한 그림자와 얇은 테두리로 만듭니다.</summary>
        private static void StyleHudCard(Image background, Color fill, int radius = HudCardRadius)
        {
            if (background == null) return;

            WizardSkin.MakeRounded(background, radius);
            background.color = fill;
            WizardSkin.SoftShadow(background.gameObject, 0.16f, 4f);
            WizardSkin.AddBorder(background.rectTransform, WizardSkin.Line, radius, 2);
        }

        /// <summary>
        /// 위저드 팝업처럼 카드 위쪽에 파란 머리줄을 깝니다. 위쪽 모서리만 둥글게 보이도록
        /// 아래쪽 절반은 네모 조각으로 덮습니다. 제목 글자는 이 머리줄 위에 흰색으로 올립니다.
        /// </summary>
        private static Image[] CreateHudHeader(Transform panel, float bottomAnchor, Color color)
        {
            GameObject rounded = new GameObject("Header", typeof(RectTransform));
            rounded.transform.SetParent(panel, false);
            SetAnchors(rounded.GetComponent<RectTransform>(), 0f, bottomAnchor, 1f, 1f);
            Image roundedImage = rounded.AddComponent<Image>();
            roundedImage.raycastTarget = false;
            StyleHudFace(roundedImage, color, HudCardRadius, false);

            GameObject square = new GameObject("HeaderSquare", typeof(RectTransform));
            square.transform.SetParent(panel, false);
            SetAnchors(square.GetComponent<RectTransform>(), 0f, bottomAnchor,
                1f, bottomAnchor + (1f - bottomAnchor) * 0.5f);
            Image squareImage = square.AddComponent<Image>();
            squareImage.color = color;
            squareImage.raycastTarget = false;

            return new[] { roundedImage, squareImage };
        }

        private static void SetHudHeaderColor(Image[] header, Color color)
        {
            if (header == null) return;
            foreach (Image image in header)
            {
                if (image != null) image.color = color;
            }
        }

        /// <summary>목록 한 줄이나 버튼처럼 카드 안에 들어가는 작은 둥근 면입니다.</summary>
        private static void StyleHudFace(Image image, Color fill, int radius, bool border)
        {
            if (image == null) return;

            WizardSkin.MakeRounded(image, radius);
            image.color = fill;
            if (border) WizardSkin.AddBorder(image.rectTransform, WizardSkin.Line, radius, 2);
        }
    }
}
