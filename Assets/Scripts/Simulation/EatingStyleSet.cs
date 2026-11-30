using System;
using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 메뉴별 식사 동작(MoCapCentral 앉은 동작 팩)입니다. Resources/EatingStyleSet 에 두면 손님이 자기 메뉴에 맞게 먹습니다.
    /// 메뉴 이름에 규칙의 낱말이 들어 있으면 그 방식으로 먹고, 맞는 규칙이 없으면 기본(포크·나이프)으로 먹습니다.
    /// </summary>
    [CreateAssetMenu(fileName = "EatingStyleSet", menuName = "Simulation/Eating Style Set")]
    public sealed class EatingStyleSet : ScriptableObject
    {
        public const string ResourcePath = "EatingStyleSet";

        public enum Style
        {
            KnifeFork,   // 써는 동작(기존 기본값): SimulationRunner.eatingGuestController
            Spoon,       // 숟가락으로 떠먹기
            Chopsticks,  // 젓가락으로 집어 먹기
            Hands        // 손으로 들고 먹기(버거·샌드위치)
        }

        [Serializable]
        public sealed class Rule
        {
            public Style style;
            [Tooltip("메뉴 이름에 이 낱말 중 하나가 들어 있으면 이 방식으로 먹습니다.")]
            public string[] keywords;
        }

        [Header("동작(애니메이터)")]
        public RuntimeAnimatorController spoonController;
        public RuntimeAnimatorController chopsticksController;
        public RuntimeAnimatorController handsController;

        [Header("손에 쥐는 도구")]
        [Tooltip("젓가락 한 짝 모델(MoCapCentral SM_Prop_Chopstick). 두 짝을 쥡니다.")]
        public GameObject chopstickPrefab;

        [Tooltip("젓가락 한 짝의 실제 길이(m)")]
        public float chopstickWorldLength = 0.23f;

        [Header("메뉴 → 먹는 방식 (위에서부터 먼저 맞는 규칙)")]
        public List<Rule> rules = new List<Rule>
        {
            new Rule { style = Style.Spoon, keywords = new[] { "국밥", "찌개", "국", "탕", "비빔밥", "죽", "카레", "수프", "스프" } },
            new Rule { style = Style.Chopsticks, keywords = new[] { "라면", "면", "국수", "우동", "백반", "짜장", "짬뽕", "초밥", "덮밥" } },
            new Rule { style = Style.Hands, keywords = new[] { "버거", "샌드위치", "핫도그", "피자" } }
        };

        /// <summary>메뉴 이름으로 먹는 방식을 고릅니다.</summary>
        public Style Resolve(string menuName)
        {
            if (string.IsNullOrWhiteSpace(menuName) || rules == null) return Style.KnifeFork;

            foreach (Rule rule in rules)
            {
                if (rule?.keywords == null) continue;
                foreach (string keyword in rule.keywords)
                {
                    if (!string.IsNullOrWhiteSpace(keyword) && menuName.Contains(keyword)) return rule.style;
                }
            }
            return Style.KnifeFork;
        }

        /// <summary>그 방식의 애니메이터. 없으면 null(기본 동작 사용).</summary>
        public RuntimeAnimatorController GetController(Style style)
        {
            switch (style)
            {
                case Style.Spoon: return spoonController;
                case Style.Chopsticks: return chopsticksController;
                case Style.Hands: return handsController;
                default: return null;
            }
        }
    }
}
