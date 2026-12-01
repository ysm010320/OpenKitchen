using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 창 아래 이동 막대·네 모서리 크기 손잡이 하나(2026-11-23). 레이를 대면 밝아지고, 잡으면 더 밝아집니다.
    /// 잡고 놓는 것만 알리고, 실제로 창을 옮기거나 키우는 계산은 HudWindowPlacement 가 합니다.
    /// 입력은 Meta 레이(PointableCanvasModule)와 PC 마우스 모두 유니티 UI 포인터 이벤트로 들어옵니다.
    /// </summary>
    public sealed class HudWindowHandle : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private HudWindowPlacement placement;
        private HudWindow window;
        private Graphic visual;
        private bool resize;
        private bool hover;
        private bool grabbing;

        /// <param name="hitArea">레이가 맞는 오브젝트(투명 판정 또는 손잡이 그림 자체)</param>
        /// <param name="visualGraphic">색이 바뀌는 그림(이동 막대·곡선 손잡이)</param>
        /// <param name="isResize">모서리 크기 손잡이면 true, 이동 막대면 false</param>
        public static HudWindowHandle Add(GameObject hitArea, HudWindowPlacement placement, HudWindow window,
            Graphic visualGraphic, bool isResize)
        {
            if (hitArea == null) return null;
            HudWindowHandle handle = hitArea.AddComponent<HudWindowHandle>();
            handle.placement = placement;
            handle.window = window;
            handle.visual = visualGraphic;
            handle.resize = isResize;
            return handle;
        }

        /// <summary>이 손잡이가 움직일 자리 담당을 바꿉니다(2026-11-29, 주방에서 매출 창 손잡이로 운영 현황 묶음을 옮기기).</summary>
        public void SetPlacement(HudWindowPlacement target)
        {
            if (placement == target) return;
            if (placement != null) placement.EndDrag(this);
            placement = target;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            Refresh();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            grabbing = true;
            Refresh();
            placement.BeginDrag(this, resize);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            placement.EndDrag(this);
        }

        /// <summary>HudWindowPlacement 가 잡기가 끝났다고 알려 줄 때(놓았거나 레이가 풀렸을 때) 부릅니다.</summary>
        public void Released()
        {
            grabbing = false;
            Refresh();
        }

        /// <summary>
        /// 평소에는 숨기고 포인터가 손잡이 둘레(잡기 판정)에 들어오거나 잡고 있을 때만 보입니다(2026-12-01, 위저드 창 모서리 크기 손잡이).
        /// 모든 창의 모서리 크기 손잡이가 이렇게 동작합니다(HUD 창·위저드 창 통일).
        /// </summary>
        public void SetHideWhenIdle(bool hide)
        {
            hideWhenIdle = hide;
            Refresh();
        }

        private bool hideWhenIdle;

        private void Refresh()
        {
            if (visual == null) return;
            HudTheme.Role role = grabbing ? HudTheme.Role.Text : hover ? HudTheme.Role.TextSub : HudTheme.Role.Bar;
            // HUD 창이 아닌 곳(위저드 창 이동 막대)은 색만 바로 바꿉니다.
            if (window != null) window.SetRole(visual, role);
            else visual.color = HudTheme.Get(role);
            // 숨김은 색이 아니라 그리기 투명도로 합니다(테마가 바뀌어 색을 다시 칠해도 숨김이 유지되게).
            visual.canvasRenderer.SetAlpha(hideWhenIdle && !hover && !grabbing ? 0f : 1f);
        }
    }
}
