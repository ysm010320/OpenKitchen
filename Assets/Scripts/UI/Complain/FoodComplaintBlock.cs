using System.Globalization;
using TMPro;
using UnityEngine;

namespace NodeSystem
{
    /// <summary>
    /// 음식 불만 블록의 UI 입력값을 관리합니다.
    ///
    /// 담당 기능:
    /// - 대상 손님 Dropdown 값 읽기
    /// - 불만 유형 Dropdown 값 읽기
    /// - 발생 확률 Dropdown 값 읽기
    /// - 제한 시간 Dropdown 값 읽기
    /// - 말풍선 문구 InputField 값 읽기
    /// - 저장된 값을 UI에 다시 복원
    ///
    /// 이 스크립트는 TextMeshPro UI 전용입니다.
    /// </summary>
    public sealed class FoodComplaintBlock :
        MonoBehaviour
    {
        [Header("음식 불만 UI")]

        [Tooltip("대상 손님 선택 Dropdown")]
        [SerializeField]
        private TMP_Dropdown targetDropdown;

        [Tooltip("불만 유형 선택 Dropdown")]
        [SerializeField]
        private TMP_Dropdown complaintTypeDropdown;

        [Tooltip("불만 발생 확률 선택 Dropdown")]
        [SerializeField]
        private TMP_Dropdown chanceDropdown;

        [Tooltip("불만 제한 시간 선택 Dropdown")]
        [SerializeField]
        private TMP_Dropdown timeLimitDropdown;

        [Tooltip("손님 머리 위에 표시할 말풍선 문구")]
        [SerializeField]
        private TMP_InputField messageInput;

        /// <summary>
        /// 현재 선택된 대상 손님 문자열을 반환합니다.
        /// Dropdown이 연결되지 않았다면 "현재 손님"을 반환합니다.
        /// </summary>
        public string Target
        {
            get
            {
                return GetSelectedText(
                    targetDropdown,
                    "현재 손님"
                );
            }
        }

        /// <summary>
        /// 현재 선택된 불만 유형 문자열을 반환합니다.
        /// Dropdown이 연결되지 않았다면 "음식 지연"을 반환합니다.
        /// </summary>
        public string ComplaintType
        {
            get
            {
                return GetSelectedText(
                    complaintTypeDropdown,
                    "음식 지연"
                );
            }
        }

        /// <summary>
        /// 현재 선택된 발생 확률을 0~100 사이 숫자로 반환합니다.
        ///
        /// 예:
        /// "20%" → 20
        /// "100%" → 100
        /// </summary>
        public float Chance
        {
            get
            {
                string selectedText =
                    GetSelectedText(
                        chanceDropdown,
                        "20%"
                    );

                float parsedValue =
                    ParseNumber(selectedText);

                return Mathf.Clamp(
                    parsedValue,
                    0f,
                    100f
                );
            }
        }

        /// <summary>
        /// 현재 선택된 제한 시간을 초 단위 숫자로 반환합니다.
        ///
        /// 예:
        /// "30초" → 30
        /// "60초" → 60
        /// </summary>
        public float TimeLimit
        {
            get
            {
                string selectedText =
                    GetSelectedText(
                        timeLimitDropdown,
                        "30초"
                    );

                float parsedValue =
                    ParseNumber(selectedText);

                return Mathf.Max(
                    1f,
                    parsedValue
                );
            }
        }

        /// <summary>
        /// 현재 입력된 말풍선 문구를 반환합니다.
        /// 입력창이 비어 있으면 기본 문구를 반환합니다.
        /// </summary>
        public string Message
        {
            get
            {
                if (
                    messageInput == null ||
                    string.IsNullOrWhiteSpace(
                        messageInput.text
                    )
                )
                {
                    return
                        "음식이 아직 안 나왔어요!";
                }

                return messageInput.text.Trim();
            }
        }

        /// <summary>
        /// 컴포넌트가 처음 활성화될 때 비어 있는 UI에 기본값을 적용합니다.
        /// Inspector에서 이미 옵션을 설정했다면 기존 값을 유지합니다.
        /// </summary>
        private void Awake()
        {
            InitializeDefaultOptions();
            InitializeDefaultMessage();
        }

        /// <summary>
        /// Dropdown에 옵션이 하나도 없을 경우에만 기본 옵션을 추가합니다.
        /// Inspector에서 직접 만든 옵션은 삭제하거나 덮어쓰지 않습니다.
        /// </summary>
        private void InitializeDefaultOptions()
        {
            // 프리팹에 예전 영어 옵션이 저장되어 있어도 실행 즉시 한국어로 바꿨음.
            if (targetDropdown != null && targetDropdown.options.Count > 0)
            {
                targetDropdown.options[0].text = "현재 손님";
                targetDropdown.RefreshShownValue();
            }

            if (complaintTypeDropdown != null && complaintTypeDropdown.options.Count > 0)
            {
                complaintTypeDropdown.options[0].text = "음식 지연";
                complaintTypeDropdown.RefreshShownValue();
            }

            if (
                targetDropdown != null &&
                targetDropdown.options.Count == 0
            )
            {
                targetDropdown.AddOptions(
                    new System.Collections.Generic
                        .List<string>
                    {
                        "현재 손님"
                    }
                );

                targetDropdown.value = 0;
                targetDropdown.RefreshShownValue();
            }

            if (
                complaintTypeDropdown != null &&
                complaintTypeDropdown.options.Count == 0
            )
            {
                complaintTypeDropdown.AddOptions(
                    new System.Collections.Generic
                        .List<string>
                    {
                        "음식 지연"
                    }
                );

                complaintTypeDropdown.value = 0;
                complaintTypeDropdown
                    .RefreshShownValue();
            }

            if (
                chanceDropdown != null &&
                chanceDropdown.options.Count == 0
            )
            {
                chanceDropdown.AddOptions(
                    new System.Collections.Generic
                        .List<string>
                    {
                        "10%",
                        "20%",
                        "30%",
                        "50%",
                        "75%",
                        "100%"
                    }
                );

                // Element 1인 20%를 기본값으로 선택합니다.
                chanceDropdown.value = 1;
                chanceDropdown.RefreshShownValue();
            }

            if (
                timeLimitDropdown != null &&
                timeLimitDropdown.options.Count == 0
            )
            {
                timeLimitDropdown.AddOptions(
                    new System.Collections.Generic
                        .List<string>
                    {
                        "10초",
                        "20초",
                        "30초",
                        "45초",
                        "60초"
                    }
                );

                // Element 2인 30초를 기본값으로 선택합니다.
                timeLimitDropdown.value = 2;
                timeLimitDropdown
                    .RefreshShownValue();
            }
        }

        /// <summary>
        /// 말풍선 입력창이 비어 있으면 기본 문구를 입력합니다.
        /// </summary>
        private void InitializeDefaultMessage()
        {
            if (
                messageInput != null &&
                string.IsNullOrWhiteSpace(
                    messageInput.text
                )
            )
            {
                messageInput.text =
                    "음식이 아직 안 나왔어요!";
            }
        }

        /// <summary>
        /// 저장된 음식 불만 블록 값을 UI에 복원합니다.
        ///
        /// NodeWorkspaceManager.LoadGraph()에서
        /// 불러오기 직후 호출합니다.
        /// </summary>
        public void SetValues(
            string target,
            string complaintType,
            float chance,
            float timeLimit,
            string message
        )
        {
            SelectOptionByText(
                targetDropdown,
                target
            );

            SelectOptionByText(
                complaintTypeDropdown,
                complaintType
            );

            SelectClosestNumberOption(
                chanceDropdown,
                chance
            );

            SelectClosestNumberOption(
                timeLimitDropdown,
                timeLimit
            );

            if (messageInput != null)
            {
                messageInput.text =
                    string.IsNullOrWhiteSpace(message)
                        ? "음식이 아직 안 나왔어요!"
                        : message;
            }
        }

        /// <summary>
        /// TMP_Dropdown에서 현재 선택된 옵션의 문자열을 반환합니다.
        /// Dropdown이 없거나 옵션이 없으면 fallback 값을 반환합니다.
        /// </summary>
        private static string GetSelectedText(
            TMP_Dropdown dropdown,
            string fallback
        )
        {
            if (dropdown == null)
            {
                return fallback;
            }

            if (
                dropdown.options == null ||
                dropdown.options.Count == 0
            )
            {
                return fallback;
            }

            if (
                dropdown.value < 0 ||
                dropdown.value >=
                    dropdown.options.Count
            )
            {
                return fallback;
            }

            string selectedText =
                dropdown.options[
                    dropdown.value
                ].text;

            if (
                string.IsNullOrWhiteSpace(
                    selectedText
                )
            )
            {
                return fallback;
            }

            return selectedText.Trim();
        }

        /// <summary>
        /// "%", "초"가 포함된 문자열에서 숫자만 추출합니다.
        ///
        /// 예:
        /// "20%" → 20
        /// "30초" → 30
        /// </summary>
        private static float ParseNumber(
            string text
        )
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return 0f;
            }

            string numberText = text
                .Replace("%", string.Empty)
                .Replace("초", string.Empty)
                .Trim();

            bool parsed = float.TryParse(
                numberText,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out float value
            );

            return parsed ? value : 0f;
        }

        /// <summary>
        /// Dropdown 옵션 중 저장된 문자열과 정확히 같은 항목을 선택합니다.
        /// 같은 항목이 없으면 기존 선택값을 유지합니다.
        /// </summary>
        private static void SelectOptionByText(
            TMP_Dropdown dropdown,
            string targetText
        )
        {
            if (dropdown == null)
            {
                return;
            }

            if (
                string.IsNullOrWhiteSpace(
                    targetText
                )
            )
            {
                return;
            }

            for (
                int i = 0;
                i < dropdown.options.Count;
                i++
            )
            {
                string optionText =
                    dropdown.options[i].text;

                if (optionText == targetText)
                {
                    dropdown.value = i;
                    dropdown.RefreshShownValue();
                    return;
                }
            }
        }

        /// <summary>
        /// 숫자로 구성된 Dropdown 옵션 중 저장값과 가장 가까운 항목을 선택합니다.
        ///
        /// 예:
        /// 저장값이 30이면 "30%" 또는 "30초" 항목을 선택합니다.
        /// </summary>
        private static void SelectClosestNumberOption(
            TMP_Dropdown dropdown,
            float targetValue
        )
        {
            if (dropdown == null)
            {
                return;
            }

            if (
                dropdown.options == null ||
                dropdown.options.Count == 0
            )
            {
                return;
            }

            int closestIndex = 0;
            float closestDistance =
                float.MaxValue;

            for (
                int i = 0;
                i < dropdown.options.Count;
                i++
            )
            {
                float optionValue =
                    ParseNumber(
                        dropdown.options[i].text
                    );

                float distance =
                    Mathf.Abs(
                        optionValue - targetValue
                    );

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestIndex = i;
                }
            }

            dropdown.value = closestIndex;
            dropdown.RefreshShownValue();
        }

        /// <summary>
        /// 현재 UI 설정값을 Unity Console에 출력합니다.
        /// Inspector 버튼이나 테스트 코드에서 호출하여 값 연결을 확인할 수 있습니다.
        /// </summary>
        public void PrintCurrentValues()
        {
            Debug.Log(
                "[FoodComplaintBlock]\n" +
                $"대상 손님: {Target}\n" +
                $"불만 유형: {ComplaintType}\n" +
                $"발생 확률: {Chance}%\n" +
                $"제한 시간: {TimeLimit}초\n" +
                $"말풍선: {Message}"
            );
        }
    }
}
