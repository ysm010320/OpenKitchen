using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 버튼 안내에 쓰는 Quest 컨트롤러 버튼 아이콘입니다(2026-11-18).
    /// 출처: Figma Community "Oculus Controller Icons" 파일. 흰색 그림 + 투명 바탕으로 바꿔 넣었으므로
    /// Image 색으로 칠하면 밝은/어두운 화면 모드 어디서나 쓸 수 있습니다.
    /// 파일 위치: Assets/Resources/UI/ControllerIcons/
    /// </summary>
    public static class ControllerIcons
    {
        public enum Button { A, B, X, Y, Menu }

        private static readonly Dictionary<Button, Sprite> Cache = new Dictionary<Button, Sprite>();

        public static Sprite Get(Button button)
        {
            if (Cache.TryGetValue(button, out Sprite sprite) && sprite != null) return sprite;

            sprite = Resources.Load<Sprite>("UI/ControllerIcons/" + FileName(button));
            if (sprite == null) Debug.LogWarning($"[ControllerIcons] {button} 아이콘을 찾지 못했습니다.");
            Cache[button] = sprite;
            return sprite;
        }

        private static string FileName(Button button)
        {
            switch (button)
            {
                case Button.A: return "button-a";
                case Button.B: return "button-b";
                case Button.X: return "button-x";
                case Button.Y: return "button-y";
                default: return "button-menu";
            }
        }
    }
}
