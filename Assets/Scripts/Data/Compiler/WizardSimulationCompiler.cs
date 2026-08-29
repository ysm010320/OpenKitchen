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
        public static string CompileToJson()
        {
            int population = Mathf.Max(1, PlayerPrefs.GetInt("WizardTotalPopulation", 100));
            int guestPercent = Mathf.Clamp(
                Mathf.RoundToInt(PlayerPrefs.GetFloat("WizardGuestPercent", 30f)), 0, 100);
            int maximumGuests = PopulationGuestCalculator.MaxGuestsUpperBound;
            HashSet<string> correctionFlags = new HashSet<string>();
            foreach (string part in PlayerPrefs.GetString("WizardGuestCorrectionFlags", string.Empty)
                         .Split(','))
            {
                string flag = part.Trim();
                if (!string.IsNullOrEmpty(flag)) correctionFlags.Add(flag);
            }
            PopulationGuestCorrections corrections =
                PopulationGuestCorrections.FromFlags(correctionFlags);
            PopulationGuestCalculation guestCalculation = PopulationGuestCalculator.Calculate(
                population, PlayerPrefs.GetInt("RestaurantCount", 0), guestPercent,
                maximumGuests, corrections);
            int totalGuests = guestCalculation.GuestCount;
            string sourceMode = PlayerPrefs.GetString("WizardGuestSourceMode",
                PopulationGuestCalculator.SourceModeBase);
            if (sourceMode == PopulationGuestCalculator.SourceModeManual)
            {
                int manualBase = Mathf.Clamp(
                    PlayerPrefs.GetInt("WizardManualGuestCount",
                        Mathf.Max(guestCalculation.BaseGuestCount,
                            PopulationGuestCalculator.MinimumGuests)),
                    PopulationGuestCalculator.MinimumGuests,
                    PopulationGuestCalculator.MaxGuestsUpperBound);
                float adjusted = manualBase;
                if (corrections.Multipliers != null)
                {
                    for (int i = 0; i < corrections.Multipliers.Length; i++)
                        adjusted *= corrections.Multipliers[i];
                }

                totalGuests = Mathf.Clamp(Mathf.RoundToInt(adjusted),
                    PopulationGuestCalculator.MinimumGuests,
                    PopulationGuestCalculator.MaxGuestsUpperBound);
            }
            else
            {
                totalGuests = Mathf.Max(1, PlayerPrefs.GetInt(
                    "WizardTotalGuestCount", guestCalculation.GuestCount));
            }
            float maxInterval = Mathf.Clamp(
                PlayerPrefs.GetFloat("WizardSpawnInterval", 8f), 1f, 30f);
            int[] teamSizes = ParseTeamSizes();

            CommandData arrival = new CommandData("GuestArrival")
            {
                totalPopulation = population,
                guestPercent = guestPercent,
                totalGuestCount = totalGuests,
                allowedTeamSizes = teamSizes,
                minTeamSize = teamSizes.Min(),
                maxTeamSize = teamSizes.Max(),
                teamInterval = Mathf.Max(0.5f, maxInterval * 0.5f),
                maxTeamInterval = maxInterval
            };

            string[] savedMenus = BlockEditorRestaurantProfile.GetSavedSimulationMenuOptions();
            string[] menuNames = savedMenus
                .Select(value => SimulationFoodMenus.Normalize(
                    value.Split(':')[0].Trim()))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct()
                .Take(6)
                .ToArray();
            if (menuNames.Length == 0)
                menuNames = (string[])SimulationFoodMenus.Names.Clone();

            int menuCookTime = Mathf.Clamp(PlayerPrefs.GetInt(
                "WizardMenuCookTime", ReadSeconds(2, 1, 10)), 1, 600);
            CommandData order = new CommandData("GuestOrder")
            {
                menuOptions = menuNames,
                menuCookTimes = Enumerable.Repeat((float)menuCookTime, menuNames.Length).ToArray()
            };

            ParseRange(ReadValue(3, 0, "5-10초"), 5f, 10f,
                out float minCookTime, out float maxCookTime);
            CommandData cooking = new CommandData("CookFood")
            {
                minCookTime = minCookTime,
                maxCookTime = maxCookTime
            };

            CommandData serveAndEat = new CommandData("ServeAndEat",
                ReadSeconds(4, 0, 5));
            CommandData wait = new CommandData("Wait", ReadSeconds(5, 0, 5));

            CommandData complaint = new CommandData("FoodComplaint")
            {
                complaintRuleId = 1,
                complaintTarget = ReadValue(6, 0, "현재 손님"),
                complaintType = ReadValue(6, 1, "음식 지연"),
                occurrenceChance = ReadNumber(6, 2, 20),
                complaintTimeLimit = ReadNumber(6, 3, 30),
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
                wait,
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

        private static string ReadValue(int step, int row, string fallback) =>
            PlayerPrefs.GetString($"RestaurantWizard_S{step}_R{row}_Value", fallback);

        private static int ReadSeconds(int step, int row, int fallback) =>
            ParseNumber(ReadValue(step, row, fallback + "초"), fallback);

        private static int ReadNumber(int step, int row, int fallback) =>
            ParseNumber(ReadValue(step, row, fallback.ToString()), fallback);

        private static int ParseNumber(string value, int fallback)
        {
            string digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
            return int.TryParse(digits, out int result) ? result : fallback;
        }

        private static void ParseRange(string value, float fallbackMin, float fallbackMax,
            out float min, out float max)
        {
            string[] parts = (value ?? string.Empty).Replace("초", string.Empty).Split('-');
            min = parts.Length > 0 && float.TryParse(parts[0].Trim(), out float parsedMin)
                ? parsedMin : fallbackMin;
            max = parts.Length > 1 && float.TryParse(parts[1].Trim(), out float parsedMax)
                ? parsedMax : fallbackMax;
            min = Mathf.Max(1f, min);
            max = Mathf.Max(min, max);
        }
    }
}
