using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Simulation.Compiler
{
    /// <summary>
    /// BlockEditorWizard의 설정을 기존 시뮬레이션이 사용하는 CommandData로 변환합니다.
    /// 기존 BlockEditor 그래프는 변경하지 않습니다.
    /// </summary>
    public static class WizardSimulationCompiler
    {
        /// <summary>
        /// 위저드 7단계(음식 조리 설정) 제거 후 PlayerPrefs 단계 인덱스를 한 번만 재배치합니다.
        /// </summary>
        public static void MigratePrefsAfterRemovingCookFoodStep()
        {
            const string flag = "WizardStepLayout_NoCookFoodPage_v1";
            if (PlayerPrefs.GetInt(flag, 0) == 1) return;

            bool hasLegacyTail =
                PlayerPrefs.HasKey("RestaurantWizard_S4_R0") ||
                PlayerPrefs.HasKey("RestaurantWizard_S4_R0_Value") ||
                PlayerPrefs.HasKey("RestaurantWizard_S6_R0") ||
                PlayerPrefs.HasKey("RestaurantWizard_S6_R0_Value");

            if (hasLegacyTail)
            {
                Dictionary<int, (int index, string value)> meal = SnapshotStep(4);
                Dictionary<int, (int index, string value)> wait = SnapshotStep(5);
                Dictionary<int, (int index, string value)> complaint = SnapshotStep(6);
                ClearStep(3);
                ClearStep(4);
                ClearStep(5);
                ClearStep(6);
                RestoreStep(3, meal);
                RestoreStep(4, wait);
                RestoreStep(5, complaint);
            }
            else
            {
                string leftoverCook = PlayerPrefs.GetString("RestaurantWizard_S3_R0_Value", string.Empty);
                if (leftoverCook.IndexOf('-') >= 0 && leftoverCook.IndexOf('초') >= 0)
                    ClearStep(3);
            }

            PlayerPrefs.SetInt(flag, 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// 위저드 기다리기 설정 단계 제거 후 PlayerPrefs 단계 인덱스를 한 번만 재배치합니다.
        /// </summary>
        public static void MigratePrefsAfterRemovingWaitStep()
        {
            const string flag = "WizardStepLayout_NoWaitPage_v1";
            if (PlayerPrefs.GetInt(flag, 0) == 1) return;

            bool hasLegacyComplaint =
                PlayerPrefs.HasKey("RestaurantWizard_S5_R0") ||
                PlayerPrefs.HasKey("RestaurantWizard_S5_R0_Value") ||
                PlayerPrefs.HasKey("RestaurantWizard_S5_R1") ||
                PlayerPrefs.HasKey("RestaurantWizard_S5_R1_Value");

            if (hasLegacyComplaint)
            {
                Dictionary<int, (int index, string value)> complaint = SnapshotStep(5);
                ClearStep(4);
                ClearStep(5);
                RestoreStep(4, complaint);
            }
            else
            {
                string leftoverWait = PlayerPrefs.GetString(
                    "RestaurantWizard_S4_R0_Value", string.Empty);
                // 대기시간 형태(예: "5초")이고 돌발 메시지 행이 없으면 클리어
                bool looksLikeWaitSeconds =
                    leftoverWait.Length > 0 &&
                    leftoverWait.IndexOf('초') >= 0 &&
                    leftoverWait.IndexOf('-') < 0 &&
                    !PlayerPrefs.HasKey("RestaurantWizard_S4_R1_Value");
                if (looksLikeWaitSeconds)
                    ClearStep(4);
            }

            PlayerPrefs.SetInt(flag, 1);
            PlayerPrefs.Save();
        }

        public static string CompileToJson()
        {
            MigratePrefsAfterRemovingCookFoodStep();
            MigratePrefsAfterRemovingWaitStep();

            int totalPopulation = Mathf.Max(0, PlayerPrefs.GetInt("WizardTotalPopulation", 0));
            if (totalPopulation <= 0)
                totalPopulation = Mathf.Max(0, PlayerPrefs.GetInt(
                    BlockEditorPopulationConnector.PopulationKey, 0));
            int corePopulation = Mathf.Max(0, PlayerPrefs.GetInt(
                PopulationGuestCalculator.CorePopulationKey, 0));
            string sourceMode = PlayerPrefs.GetString("WizardGuestSourceMode",
                PopulationGuestCalculator.SourceModeBase);
            int populationBasis = sourceMode == PopulationGuestCalculator.SourceModeCore
                ? corePopulation
                : totalPopulation;

            int maximumGuests = PopulationGuestCalculator.MaxGuestsUpperBound;
            HashSet<string> correctionFlags = new HashSet<string>();
            foreach (string part in PlayerPrefs.GetString("WizardGuestCorrectionFlags", string.Empty)
                         .Split(','))
            {
                string flag = part.Trim();
                if (!string.IsNullOrEmpty(flag)) correctionFlags.Add(flag);
            }
            BlockEditorWizardPanel.ApplyTimeInputMode(correctionFlags);
            BlockEditorWizardPanel.ApplyDayInputMode(correctionFlags);
            PopulationGuestCorrections corrections =
                PopulationGuestCorrections.FromFlags(correctionFlags);
            PopulationGuestCalculation guestCalculation = PopulationGuestCalculator.Calculate(
                populationBasis, PlayerPrefs.GetInt("RestaurantCount", 0),
                maximumGuests, corrections);
            int totalGuests = guestCalculation.GuestCount;
            if (sourceMode == PopulationGuestCalculator.SourceModeManual)
            {
                int manualBase = Mathf.Clamp(
                    PlayerPrefs.GetInt("WizardManualGuestCount",
                        Mathf.Max(guestCalculation.BaseGuestCount,
                            PopulationGuestCalculator.ManualGuestsLowerBound)),
                    PopulationGuestCalculator.ManualGuestsLowerBound,
                    PopulationGuestCalculator.ManualGuestsUpperBound);
                float adjusted = manualBase;
                if (corrections.Multipliers != null)
                {
                    for (int i = 0; i < corrections.Multipliers.Length; i++)
                        adjusted *= corrections.Multipliers[i];
                }

                totalGuests = Mathf.Clamp(Mathf.RoundToInt(adjusted),
                    PopulationGuestCalculator.GetMinimumGuests(),
                    PopulationGuestCalculator.ManualGuestsUpperBound);
            }
            else
            {
                totalGuests = Mathf.Max(PopulationGuestCalculator.GetMinimumGuests(), PlayerPrefs.GetInt(
                    "WizardTotalGuestCount", guestCalculation.GuestCount));
            }
            // 다음 팀 간격(시뮬레이션 초): 랜덤이면 범위 안에서, 아니면 정확히 그 간격.
            BlockEditorWizardPanel.GetTeamIntervalRange(
                out float minTeamIntervalSeconds, out float maxTeamIntervalSeconds);
            int[] teamSizes = ParseTeamSizes();
            int salesTeamCount =
                sourceMode == PopulationGuestCalculator.SourceModeSales &&
                BlockEditorWizardPanel.TryCalculateSalesTeams(out int salesTeams)
                    ? salesTeams
                    : 0;
            BlockEditorWizardPanel.TryGetArrivalSchedule(
                out float arrivalDuration, out float[] arrivalWeights);
            BlockEditorWizardPanel.TryGetExperienceDuration(out float timeLimit);
            // 손님 대기시간(분). 시간압축을 켜면 1분=1초다.
            int waitMinutes = BlockEditorWizardPanel.UsesGuestWaitDirect()
                ? BlockEditorWizardPanel.GetGuestWaitDirectMinutes()
                : Mathf.Max(1, ParseNumber(
                    ReadValue(1, 2, BlockEditorWizardPanel.GuestWaitTimeDefault), 30));
            float guestMaxWaitSeconds = BlockEditorWizardPanel.IsTimeCompressOn()
                ? waitMinutes
                : waitMinutes * 60f;

            CommandData arrival = new CommandData("GuestArrival")
            {
                totalPopulation = Mathf.Max(1, totalPopulation),
                guestPercent = 100f,
                totalGuestCount = salesTeamCount > 0 ? 0 : totalGuests,
                totalTeamCount = salesTeamCount,
                arrivalDurationSeconds = arrivalDuration,
                arrivalWeights = arrivalWeights,
                simulationTimeLimitSeconds = timeLimit,
                guestMaxWaitSeconds = guestMaxWaitSeconds,
                allowedTeamSizes = teamSizes,
                minTeamSize = teamSizes.Min(),
                maxTeamSize = teamSizes.Max(),
                teamInterval = minTeamIntervalSeconds,
                maxTeamInterval = maxTeamIntervalSeconds
            };

            string[] savedMenus = BlockEditorRestaurantProfile.GetSavedSimulationMenuOptions();
            string[] allMenuNames = savedMenus
                .Select(value => SimulationFoodMenus.Normalize(
                    value.Split(':')[0].Trim()))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct()
                .ToArray();
            if (allMenuNames.Length == 0)
                allMenuNames = (string[])SimulationFoodMenus.Names.Clone();

            string[] menuNames = allMenuNames;

            // 시간압축은 시간대 창에서 한 번만 정하고 조리·식사 시간에 같이 적용한다.
            bool cookCompress = BlockEditorWizardPanel.IsTimeCompressOn();
            bool eatCompress = cookCompress;
            Dictionary<string, int> cookMinutes = LoadWizardMenuCookMinutes();
            Dictionary<string, int> eatSeconds = LoadWizardMenuEatSeconds();
            float[] menuCookTimes = new float[menuNames.Length];
            float[] menuCookReportSeconds = new float[menuNames.Length];
            float[] menuEatTimes = new float[menuNames.Length];
            for (int i = 0; i < menuNames.Length; i++)
            {
                int minutes = cookMinutes.TryGetValue(menuNames[i], out int savedCook)
                    ? Mathf.Clamp(savedCook, 1, 1440)
                    : 10;
                float cookSeconds = cookCompress ? minutes : minutes * 60f;
                menuCookTimes[i] = Mathf.Max(1f, cookSeconds);
                menuCookReportSeconds[i] = minutes * 60f;

                int eat = eatSeconds.TryGetValue(menuNames[i], out int savedEat)
                    ? Mathf.Clamp(savedEat, 1, 1440)
                    : 5;
                float eatSecondsValue = eatCompress ? eat : eat * 60f;
                menuEatTimes[i] = Mathf.Max(1f, eatSecondsValue);
            }

            CommandData order = new CommandData("GuestOrder")
            {
                menuOptions = menuNames,
                menuCookTimes = menuCookTimes,
                menuCookReportSeconds = menuCookReportSeconds,
                menuEatTimes = menuEatTimes
            };

            // 위저드에서 최소·최대 조리시간 단계 제거 → CookFood는 기본 구간 사용
            CommandData cooking = new CommandData("CookFood")
            {
                minCookTime = 5f,
                maxCookTime = 10f
            };

            // count는 유닛 eatDuration이 없을 때 쓰는 폴백 식사시간
            CommandData serveAndEat = new CommandData("ServeAndEat", 5);

            CommandData complaint = new CommandData("FoodComplaint")
            {
                complaintRuleId = 1,
                complaintTarget = ReadValue(4, 0, "현재 손님"),
                complaintType = ReadValue(4, 1, "음식 지연"),
                occurrenceChance = ReadNumber(4, 2, 20),
                complaintTimeLimit = 30f,
                complaintTimeLimitCookRatio = ReadComplaintLimitRatio(out bool complaintRandom),
                complaintTimeLimitRandom = complaintRandom,
                complaintTimeLimitRandomMin = BlockEditorWizardPanel.ComplaintLimitRandomMin,
                complaintTimeLimitRandomMax = BlockEditorWizardPanel.ComplaintLimitRandomMax,
                complaintMessage = PlayerPrefs.GetString(
                    "WizardComplaintMessage", "음식이 너무 늦게 나와요!"),
                maxConcurrentComplaints = 1
            };

            CommandData[] commands =
            {
                arrival,
                new CommandData("SeatGuest"),
                order,
                cooking,
                serveAndEat,
                complaint
            };
            return JsonUtility.ToJson(new CommandDataList(commands));
        }

        private static int[] ParseTeamSizes()
        {
            List<int> values = new List<int>();
            foreach (string part in PlayerPrefs.GetString(
                         "WizardSelectedTeamSizes", "3,4").Split(','))
                if (int.TryParse(part, out int size) && size >= 1 && size <= 6 &&
                    !values.Contains(size)) values.Add(size);
            return values.Count > 0 ? values.OrderBy(value => value).ToArray() : new[] { 3, 4 };
        }

        private static Dictionary<string, int> LoadWizardMenuCookMinutes()
        {
            Dictionary<string, int> result = new Dictionary<string, int>();
            string json = PlayerPrefs.GetString("WizardMenuCookTimesJson", string.Empty);
            if (string.IsNullOrWhiteSpace(json)) return result;
            WizardMenuCookTimeCatalog catalog =
                JsonUtility.FromJson<WizardMenuCookTimeCatalog>(json);
            if (catalog?.items == null) return result;
            foreach (WizardMenuCookTimeEntry entry in catalog.items)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.name)) continue;
                AddMenuTime(result, entry.name, Mathf.Clamp(entry.minutes, 1, 1440));
            }
            return result;
        }

        /// <summary>
        /// 위저드는 사용자가 쓴 메뉴 이름으로 저장하고, 시뮬레이션은 카탈로그 이름으로 바꾼 뒤 찾는다
        /// (예: 갈비김치찌개 → 김치찌개). 두 이름 모두로 찾을 수 있게 넣는다.
        /// </summary>
        private static void AddMenuTime(Dictionary<string, int> result, string name, int minutes)
        {
            string raw = name.Trim();
            result[raw] = minutes;
            string normalized = SimulationFoodMenus.Normalize(raw);
            if (!string.IsNullOrWhiteSpace(normalized) && !result.ContainsKey(normalized))
                result[normalized] = minutes;
        }

        private static Dictionary<string, int> LoadWizardMenuEatSeconds()
        {
            Dictionary<string, int> result = new Dictionary<string, int>();
            string json = PlayerPrefs.GetString("WizardMenuEatTimesJson", string.Empty);
            if (string.IsNullOrWhiteSpace(json)) return result;
            WizardMenuEatTimeCatalog catalog =
                JsonUtility.FromJson<WizardMenuEatTimeCatalog>(json);
            if (catalog?.items == null) return result;
            foreach (WizardMenuEatTimeEntry entry in catalog.items)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.name)) continue;
                AddMenuTime(result, entry.name, Mathf.Clamp(entry.seconds, 1, 1440));
            }
            return result;
        }

        private static string ReadValue(int step, int row, string fallback) =>
            PlayerPrefs.GetString($"RestaurantWizard_S{step}_R{row}_Value", fallback);

        /// <summary>
        /// 돌발상황 제한 시간 배율을 읽는다. "0.5배" → 0.5, "랜덤" → 랜덤(배율은 기본값).
        /// 예전에 저장된 "30초" 같은 값이나 읽을 수 없는 값은 권장 배율(0.5배)로 본다.
        /// </summary>
        private static float ReadComplaintLimitRatio(out bool random)
        {
            string value = ReadValue(4, 3, BlockEditorWizardPanel.ComplaintLimitDefault).Trim();
            random = value == BlockEditorWizardPanel.ComplaintLimitRandom;
            float fallback = ParseRatio(BlockEditorWizardPanel.ComplaintLimitDefault, 0.5f);
            if (random) return fallback;
            return value.EndsWith("배") ? ParseRatio(value, fallback) : fallback;
        }

        private static float ParseRatio(string value, float fallback)
        {
            string number = (value ?? string.Empty).Replace("배", string.Empty).Trim();
            return float.TryParse(number, System.Globalization.NumberStyles.Float,
                       System.Globalization.CultureInfo.InvariantCulture, out float ratio) && ratio > 0f
                ? ratio
                : fallback;
        }

        private static int ReadNumber(int step, int row, int fallback) =>
            ParseNumber(ReadValue(step, row, fallback.ToString()), fallback);

        private static int ParseNumber(string value, int fallback)
        {
            string digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
            return int.TryParse(digits, out int result) ? result : fallback;
        }

        private static Dictionary<int, (int index, string value)> SnapshotStep(int step)
        {
            Dictionary<int, (int index, string value)> result =
                new Dictionary<int, (int index, string value)>();
            for (int row = 0; row < 8; row++)
            {
                string key = $"RestaurantWizard_S{step}_R{row}";
                string valueKey = key + "_Value";
                bool hasIndex = PlayerPrefs.HasKey(key);
                bool hasValue = PlayerPrefs.HasKey(valueKey);
                if (!hasIndex && !hasValue) continue;
                result[row] = (
                    hasIndex ? PlayerPrefs.GetInt(key, 0) : 0,
                    hasValue ? PlayerPrefs.GetString(valueKey, string.Empty) : string.Empty);
            }
            return result;
        }

        private static void RestoreStep(int step, Dictionary<int, (int index, string value)> data)
        {
            if (data == null) return;
            foreach (KeyValuePair<int, (int index, string value)> pair in data)
            {
                string key = $"RestaurantWizard_S{step}_R{pair.Key}";
                PlayerPrefs.SetInt(key, pair.Value.index);
                if (!string.IsNullOrEmpty(pair.Value.value))
                    PlayerPrefs.SetString(key + "_Value", pair.Value.value);
            }
        }

        private static void ClearStep(int step)
        {
            for (int row = 0; row < 8; row++)
            {
                string key = $"RestaurantWizard_S{step}_R{row}";
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.DeleteKey(key + "_Value");
            }
        }

        [Serializable]
        private sealed class WizardMenuCookTimeCatalog
        {
            public List<WizardMenuCookTimeEntry> items = new List<WizardMenuCookTimeEntry>();
        }

        [Serializable]
        private sealed class WizardMenuCookTimeEntry
        {
            public string name;
            public int minutes;
        }

        [Serializable]
        private sealed class WizardMenuEatTimeCatalog
        {
            public List<WizardMenuEatTimeEntry> items = new List<WizardMenuEatTimeEntry>();
        }

        [Serializable]
        private sealed class WizardMenuEatTimeEntry
        {
            public string name;
            public int seconds;
        }
    }
}
