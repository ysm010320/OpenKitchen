using System;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 새 디자인 HUD 창의 색 묶음입니다(2026-11-18 결정).
    /// - 밝게: 지금 위저드 계열(흰 카드 + 파란 포인트)을 정리한 모양
    /// - 어둡게: Meta Horizon OS 창처럼 어두운 반투명 유리
    /// 설정 창에서 고르고 PlayerPrefs 에 저장합니다. 값이 바뀌면 Changed 로 알려, 열린 창이 바로 색을 바꿉니다.
    /// </summary>
    public static class HudTheme
    {
        private const string PrefKey = "HudThemeDark";

        /// <summary>테마가 바뀌었을 때 알립니다.</summary>
        public static event Action Changed;

        public enum Role
        {
            Surface,     // 창 바탕
            Row,         // 버튼·행 바탕(조용한 면)
            Line,        // 구분선
            Text,        // 본문 글자
            TextSub,     // 보조 글자
            Title,       // 제목 글자
            AccentFill,  // 고른 항목 바탕
            OnAccent,    // 고른 항목 글자
            DangerFill,  // 위험(종료) 버튼 바탕
            OnDanger,    // 위험 버튼 글자
            Bar,         // 창 아래 이동 막대
            // 상태 창(2026-11-19)
            InfoFill,    // 테이블 번호 배지 바탕
            OnInfo,      // 배지 글자
            Number,      // 강조 숫자·진행 막대
            WarnFill,    // 기다리는 상태 칩 바탕(서빙 대기)
            OnWarn,      // 기다리는 상태 칩 글자
            GoodFill,    // 정상 칩 바탕
            OnGood       // 정상 칩 글자
        }

        public static bool IsDark
        {
            get => PlayerPrefs.GetInt(PrefKey, 0) == 1;
            set
            {
                if (IsDark == value) return;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        public static Color Get(Role role)
        {
            return IsDark ? Dark(role) : Light(role);
        }

        private static Color Light(Role role)
        {
            switch (role)
            {
                case Role.Surface: return Hex(0xFFFFFF, 0.97f);
                case Role.Row: return Hex(0xF1EFE8);
                case Role.Line: return Hex(0xD3D1C7);
                case Role.Text: return Hex(0x2C2C2A);
                case Role.TextSub: return Hex(0x5F5E5A);
                case Role.Title: return Hex(0x0C447C);
                case Role.AccentFill: return Hex(0x185FA5);
                case Role.OnAccent: return Hex(0xE6F1FB);
                case Role.DangerFill: return Hex(0xFCEBEB);
                case Role.OnDanger: return Hex(0xA32D2D);
                case Role.Bar: return Hex(0xB4B2A9);
                case Role.InfoFill: return Hex(0xE6F1FB);
                case Role.OnInfo: return Hex(0x0C447C);
                case Role.Number: return Hex(0x185FA5);
                case Role.WarnFill: return Hex(0xFAEEDA);
                case Role.OnWarn: return Hex(0x633806);
                case Role.GoodFill: return Hex(0xEAF3DE);
                case Role.OnGood: return Hex(0x27500A);
                default: return Color.magenta;
            }
        }

        private static Color Dark(Role role)
        {
            switch (role)
            {
                case Role.Surface: return Hex(0x2C2C2A, 0.92f);
                case Role.Row: return Hex(0x444441);
                case Role.Line: return Hex(0x5F5E5A);
                case Role.Text: return Hex(0xF1EFE8);
                case Role.TextSub: return Hex(0xB4B2A9);
                case Role.Title: return Hex(0xF1EFE8);
                case Role.AccentFill: return Hex(0xF1EFE8);
                case Role.OnAccent: return Hex(0x2C2C2A);
                case Role.DangerFill: return Hex(0xA32D2D);
                case Role.OnDanger: return Hex(0xFCEBEB);
                case Role.Bar: return Hex(0x888780);
                case Role.InfoFill: return Hex(0x0C447C);
                case Role.OnInfo: return Hex(0xE6F1FB);
                case Role.Number: return Hex(0x85B7EB);
                case Role.WarnFill: return Hex(0x633806);
                case Role.OnWarn: return Hex(0xFAEEDA);
                case Role.GoodFill: return Hex(0x27500A);
                case Role.OnGood: return Hex(0xEAF3DE);
                default: return Color.magenta;
            }
        }

        private static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
        }
    }
}
