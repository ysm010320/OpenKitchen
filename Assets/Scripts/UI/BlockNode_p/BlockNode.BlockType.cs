using UnityEngine;
using UnityEngine.UI;

namespace NodeSystem
{
    /// <summary>
    /// BlockNode의 블록 타입 설정과 타입별 입력 UI 구성을 담당
    /// </summary>
    public partial class BlockNode
    {
        /// <summary>
        /// 블록 종류를 설정하고 종류에 맞는 입력 UI와 기본값을 표시
        /// </summary>
        /// <param name="newType">새로 적용할 블록 타입 문자열</param>ㄴ
        public void SetBlockType(string newType)
        {
            blockType = newType;
            blockName = newType;

            UpdateBlockTitle(newType);
            ResetInputFieldState();

            switch (newType)
            {
                case "OrderFood":
                    SetPrimaryInput(
                        "",
                        InputField.ContentType.Standard
                    );
                    break;

                case "MoveToTable":
                    SetPrimaryInput(
                        "1",
                        InputField.ContentType.IntegerNumber
                    );
                    break;

                case "SpawnGuest":
                    SetPrimaryInput(
                        "1",
                        InputField.ContentType.IntegerNumber
                    );
                    break;

                case "WaitNextGuest":
                    SetPrimaryInput(
                        "10",
                        InputField.ContentType.IntegerNumber
                    );
                    break;

                case "WaitFood":
                    SetPrimaryInput(
                        "5",
                        InputField.ContentType.IntegerNumber
                    );
                    break;

                case "ChooseFood":
                    SetPrimaryInput(
                        "1",
                        InputField.ContentType.IntegerNumber
                    );
                    break;

                case "SetGender":
                    ConfigureSetGenderBlock();
                    break;

                case "EatFood":
                    SetPrimaryInput(
                        "5",
                        InputField.ContentType.IntegerNumber
                    );
                    break;

                case "PopulationGuest":
                    ConfigurePopulationGuestBlock();
                    break;

                default:
                    SetPrimaryInput(
                        "",
                        InputField.ContentType.Standard
                    );
                    break;
            }
        }

        /// <summary>
        /// 블록 타입에 따라 Header/Title에 표시되는 블록 제목을 변경
        /// </summary>
        /// <param name="newType">제목에 반영할 블록 타입.</param>
        private void UpdateBlockTitle(string newType)
        {
            Transform titleObject =
                transform.Find("Header/Title");

            if (titleObject == null)
            {
                return;
            }

            Text titleText =
                titleObject.GetComponent<Text>();

            if (titleText == null)
            {
                return;
            }

            switch (newType)
            {
                case "SetGender":
                    titleText.text =
                        "Select Gender (Female/Male)";
                    break;

                case "WaitNextGuest":
                    titleText.text =
                        "Wait Next Guest";
                    break;

                case "EatFood":
                    titleText.text = "Eat Food";
                    break;

                case "PopulationGuest":
                    titleText.text =
                        "Population Guest";
                    break;

                default:
                    titleText.text = newType;
                    break;
            }
        }

        /// <summary>
        /// 블록 타입 변경 전에 첫 번째 입력창을 기본 배치로 복구하고,
        /// 두 번째 입력창을 비활성화
        /// </summary>
        private void ResetInputFieldState()
        {
            RestoreSingleInputLayout();

            if (parameterInput != null)
            {
                parameterInput.gameObject.SetActive(true);
            }

            if (parameterInput2 != null)
            {
                parameterInput2.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// SetGender 블록 전용 UI를 설정
        /// 첫 번째 입력값은 여성 수, 두 번째 입력값은 남성 수로 사용
        /// </summary>
        private void ConfigureSetGenderBlock()
        {
            if (parameterInput == null)
            {
                return;
            }

            CreateSecondInputField();

            RectTransform firstInputRect =
                parameterInput.GetComponent<RectTransform>();

            if (firstInputRect != null)
            {
                firstInputRect.anchorMin =
                    new Vector2(0.1f, 0.1f);

                firstInputRect.anchorMax =
                    new Vector2(0.45f, 0.4f);

                firstInputRect.offsetMin = Vector2.zero;
                firstInputRect.offsetMax = Vector2.zero;
            }

            parameterInput.gameObject.SetActive(true);

            parameterInput.contentType =
                InputField.ContentType.IntegerNumber;

            parameterInput.text = "1";

            if (parameterInput2 != null)
            {
                parameterInput2.gameObject.SetActive(true);

                parameterInput2.contentType =
                    InputField.ContentType.IntegerNumber;

                parameterInput2.text = "1";
            }
        }

        /// <summary>
        /// PopulationGuest 블록 전용 UI를 활성화하고 기본 인구 설정값을 적용
        /// </summary>
        private void ConfigurePopulationGuestBlock()
        {
            if (parameterInput != null)
            {
                parameterInput.gameObject.SetActive(false);
            }

            if (parameterInput2 != null)
            {
                parameterInput2.gameObject.SetActive(false);
            }

            PopulationGuestBlock populationBlock =
                GetComponent<PopulationGuestBlock>();

            if (populationBlock == null)
            {
                populationBlock =
                    GetComponentInChildren
                        <PopulationGuestBlock>(true);
            }

            if (populationBlock == null)
            {
                Debug.LogError(
                    "PopulationGuestBlock 컴포넌트가 " +
                    $"블록에 없습니다. 블록 ID: {blockId}"
                );

                return;
            }

            populationBlock.gameObject.SetActive(true);

            populationBlock.SetValues(
                100, // 전체 인구 수
                30f, // 전체 인구 중 손님 비율
                50f, // 손님 중 남성 비율
                5f   // 손님 입장 간격
            );
        }

        /// <summary>
        /// 현재 blockType에 맞춰 입력창과 전용 UI의 표시 상태를 복구
        /// Awake 실행 시 기존 프리팹 상태를 반영하기 위해 사용
        /// </summary>
        private void UpdateInputFieldVisibility()
        {
            if (blockType == "PopulationGuest")
            {
                ConfigurePopulationGuestBlock();
                return;
            }

            if (blockType == "SetGender")
            {
                ConfigureSetGenderBlock();
                return;
            }

            RestoreSingleInputLayout();

            if (parameterInput != null)
            {
                parameterInput.gameObject.SetActive(true);
            }

            if (parameterInput2 != null)
            {
                parameterInput2.gameObject.SetActive(false);
            }
        }
    }
}
