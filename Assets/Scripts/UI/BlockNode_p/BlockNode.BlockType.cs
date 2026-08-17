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
                case "GuestArrival":
                    if (GetComponent<GuestArrivalBlock>() == null)
                    {
                        gameObject.AddComponent<GuestArrivalBlock>();
                    }
                    break;

                case "GuestOrder":
                    ConfigureMenuSlotInputs();
                    break;

                case "SeatGuest":
                case "ComplaintRule":
                    HideParameterInputs();
                    break;

                case "CookFood":
                    SetPrimaryInput("5-10", InputField.ContentType.Standard);
                    break;

                case "ServeAndEat":
                case "Wait":
                    SetPrimaryInput("5", InputField.ContentType.IntegerNumber);
                    break;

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

            ApplyComplaintBlockVisualStyle();
        }

        /// <summary>
        /// 블록 타입에 따라 Header/Title에 표시되는 블록 제목을 변경
        /// </summary>
        /// <param name="newType">제목에 반영할 블록 타입.</param>
        private void ApplyComplaintBlockVisualStyle()
        {
            Image rootImage = GetComponent<Image>();
            if (rootImage != null)
            {
                rootImage.color = new Color(0.25f, 0.25f, 0.25f, 1f);
            }

            Transform header = transform.Find("Header");
            if (header != null)
            {
                Image headerImage = header.GetComponent<Image>();
                if (headerImage != null)
                {
                    switch (blockType)
                    {
                        case "GuestArrival": headerImage.color = new Color(0.62f, 0.82f, 0.96f); break;
                        case "SeatGuest": headerImage.color = new Color(0.68f, 0.88f, 0.76f); break;
                        case "GuestOrder": headerImage.color = new Color(0.98f, 0.86f, 0.62f); break;
                        case "CookFood": headerImage.color = new Color(0.76f, 0.80f, 0.86f); break;
                        case "ServeAndEat": headerImage.color = new Color(0.91f, 0.72f, 0.86f); break;
                        case "Wait": headerImage.color = new Color(0.65f, 0.88f, 0.88f); break;
                        case "ComplaintRule": headerImage.color = new Color(0.98f, 0.73f, 0.62f); break;
                        default: headerImage.color = new Color(0.70f, 0.82f, 0.94f); break;
                    }
                }

                RectTransform headerRect = header.GetComponent<RectTransform>();
                if (headerRect != null)
                {
                    headerRect.sizeDelta = new Vector2(headerRect.sizeDelta.x, 38f);
                }

                Text title = header.GetComponentInChildren<Text>(true);
                if (title != null)
                {
                    title.color = new Color(0.16f, 0.18f, 0.22f);
                    title.fontStyle = FontStyle.Bold;
                    title.fontSize = 16;
                }
            }

            foreach (InputField input in GetComponentsInChildren<InputField>(true))
            {
                Image image = input.GetComponent<Image>();
                if (image != null)
                {
                    image.color = new Color(0.9608f, 0.9608f, 0.9608f, 1f);
                }
            }

            foreach (NodePin pin in inputPins)
            {
                if (pin != null && pin.TryGetComponent(out Image image))
                {
                    image.color = new Color(0.9321f, 0.6102f, 0.7943f, 1f);
                }
            }

            foreach (NodePin pin in outputPins)
            {
                if (pin != null && pin.TryGetComponent(out Image image))
                {
                    image.color = new Color(0.4625f, 0.9925f, 0.5204f, 1f);
                }
            }
        }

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
                case "GuestArrival":
                    titleText.text = "손님 입장 설정";
                    break;
                case "GuestOrder":
                    titleText.text = "테이블별 메뉴 주문";
                    break;
                case "SeatGuest":
                    titleText.text = "빈 테이블 자동 착석";
                    break;
                case "CookFood":
                    titleText.text = "음식 조리";
                    break;
                case "ServeAndEat":
                    titleText.text = "음식 서빙 및 식사";
                    break;
                case "Wait":
                    titleText.text = "시간 기다리기";
                    break;
                case "ComplaintRule":
                    titleText.text = "돌발상황 설정";
                    break;

                case "SetGender":
                    titleText.text = "손님 성별 선택";
                    break;

                case "WaitNextGuest":
                    titleText.text = "다음 손님 기다리기";
                    break;

                case "EatFood":
                    titleText.text = "음식 먹기";
                    break;

                case "PopulationGuest":
                    titleText.text = "전체 손님 비율 설정";
                    break;

                case "SpawnGuest":
                    titleText.text = "손님 생성";
                    break;
                case "MoveToTable":
                    titleText.text = "테이블로 이동";
                    break;
                case "Sit":
                    titleText.text = "손님 착석";
                    break;
                case "ChooseFood":
                    titleText.text = "메뉴 선택";
                    break;
                case "OrderFood":
                    titleText.text = "주문 받기";
                    break;
                case "WaitFood":
                    titleText.text = "음식 기다리기";
                    break;
                case "MakeFood":
                    titleText.text = "음식 만들기";
                    break;
                case "FoodComplaint":
                    titleText.text = "돌발상황 설정";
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

            foreach (InputField menuInput in menuSlotInputs)
            {
                if (menuInput != null)
                {
                    menuInput.gameObject.SetActive(false);
                }
            }

            foreach (Dropdown menuDropdown in menuSlotDropdowns)
            {
                if (menuDropdown != null)
                {
                    menuDropdown.gameObject.SetActive(false);
                }
            }

            if (parameterInput != null)
            {
                parameterInput.gameObject.SetActive(true);
            }

            if (parameterInput2 != null)
            {
                parameterInput2.gameObject.SetActive(false);
            }
        }

        private void ConfigureTwoNumberInputs(string firstValue, string secondValue)
        {
            CreateSecondInputField();

            RectTransform firstRect =
                parameterInput.GetComponent<RectTransform>();

            firstRect.anchorMin = new Vector2(0.1f, 0.1f);
            firstRect.anchorMax = new Vector2(0.45f, 0.4f);
            firstRect.offsetMin = Vector2.zero;
            firstRect.offsetMax = Vector2.zero;

            parameterInput.contentType = InputField.ContentType.IntegerNumber;
            parameterInput2.contentType = InputField.ContentType.IntegerNumber;
            parameterInput.text = firstValue;
            parameterInput2.text = secondValue;
        }

        private void ConfigureGuestArrivalInputs()
        {
            ConfigureTwoNumberInputs("3", "3-4 / 5-10");
            parameterInput2.contentType = InputField.ContentType.Standard;
        }

        private void HideParameterInputs()
        {
            if (parameterInput != null)
            {
                parameterInput.gameObject.SetActive(false);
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
