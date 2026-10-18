using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// FoodMenuCatalog 에셋(Resources/FoodMenuCatalog)을 읽어 메뉴 이름으로 항목을 찾아 주는 도우미입니다.
    /// 카탈로그가 없거나 비어 있으면 HasCatalog 가 false 여서 기존 방식이 그대로 쓰입니다.
    /// </summary>
    public static class FoodMenuRegistry
    {
        private const string ResourceName = "FoodMenuCatalog";

        private static FoodMenuCatalog catalog;
        private static bool loaded;

        private static void Load()
        {
            if (loaded && (catalog != null || !Application.isPlaying)) return;

            catalog = Resources.Load<FoodMenuCatalog>(ResourceName);
            loaded = true;
        }

        /// <summary>메뉴 항목이 하나라도 등록되어 있는지 확인합니다.</summary>
        public static bool HasCatalog
        {
            get
            {
                Load();
                return catalog != null && catalog.entries != null &&
                       catalog.entries.Any(entry => entry != null && !string.IsNullOrWhiteSpace(entry.menuName));
            }
        }

        private static IEnumerable<FoodMenuCatalog.Entry> ValidEntries()
        {
            Load();
            if (catalog == null || catalog.entries == null) yield break;

            foreach (FoodMenuCatalog.Entry entry in catalog.entries)
            {
                if (entry != null && !string.IsNullOrWhiteSpace(entry.menuName)) yield return entry;
            }
        }

        public static string[] Names()
        {
            return ValidEntries().Select(entry => entry.menuName.Trim()).ToArray();
        }

        public static float[] CookSeconds()
        {
            return ValidEntries().Select(entry => Mathf.Max(1f, entry.recommendedCookSeconds)).ToArray();
        }

        /// <summary>메뉴판 기본 입력용 "이름:값" 목록을 만듭니다.</summary>
        public static string[] DefaultMenuOptions(int maxCount)
        {
            return ValidEntries()
                .Take(maxCount)
                .Select(entry => entry.menuName.Trim() + ":" + Mathf.RoundToInt(entry.recommendedCookSeconds))
                .ToArray();
        }

        private static string Key(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Replace(" ", string.Empty).ToLowerInvariant();
        }

        /// <summary>
        /// 메뉴 이름에 해당하는 카탈로그 항목을 찾습니다.
        /// 1) 이름이 정확히 같음 → 2) 별칭이 정확히 같음 → 3) 입력한 이름 안에 카탈로그 이름이 들어 있음(가장 긴 것).
        /// </summary>
        public static bool TryGetEntry(string menu, out FoodMenuCatalog.Entry found)
        {
            found = null;
            string key = Key(menu);
            if (key.Length == 0) return false;

            List<FoodMenuCatalog.Entry> entries = ValidEntries().ToList();

            foreach (FoodMenuCatalog.Entry entry in entries)
            {
                if (Key(entry.menuName) == key) { found = entry; return true; }
            }

            foreach (FoodMenuCatalog.Entry entry in entries)
            {
                if (entry.aliases != null && entry.aliases.Any(alias => Key(alias) == key))
                {
                    found = entry;
                    return true;
                }
            }

            int bestLength = 0;
            foreach (FoodMenuCatalog.Entry entry in entries)
            {
                string entryKey = Key(entry.menuName);
                if (entryKey.Length > bestLength && key.Contains(entryKey))
                {
                    bestLength = entryKey.Length;
                    found = entry;
                }
            }

            return found != null;
        }

        /// <summary>
        /// 입력한 메뉴 이름을 카탈로그의 정식 이름으로 바꿉니다.
        /// 비어 있으면 첫 번째 메뉴, 카탈로그에 없는 이름이면 null 을 반환합니다.
        /// </summary>
        public static string Normalize(string menu)
        {
            if (string.IsNullOrWhiteSpace(menu))
            {
                FoodMenuCatalog.Entry first = ValidEntries().FirstOrDefault();
                return first != null ? first.menuName.Trim() : null;
            }

            return TryGetEntry(menu, out FoodMenuCatalog.Entry entry) ? entry.menuName.Trim() : null;
        }
    }
}
