using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NodeSystem
{
    /// <summary>
    /// BlockNode의 입력창 생성, 연결, 배치 및 입력값 조회 기능을 담당
    /// </summary>
    public partial class BlockNode
    {
        /// <summary>
        /// 기존 ParameterInput이 있으면 연결하고,
        /// 없으면 새로 생성
        /// </summary>
        private void ConnectOrCreateParameterInput()
        {
            Transform existingInput =
                transform.Find("ParameterInput");

            if (existingInput != null)
            {
                parameterInput =
                    existingInput.GetComponent<InputField>();
            }

            if (parameterInput == null)
            {
                CreateInputField();
            }
        }

        /// <summary>
        /// 프리팹에 이미 생성된 두 번째 입력창이 있다면 연결
        /// </summary>
        private void ConnectExistingSecondInput()
        {
            Transform existingSecondInput =
                transform.Find("ParameterInput2");

            if (existingSecondInput != null)
            {
                parameterInput2 =
                    existingSecondInput.GetComponent<InputField>();
            }
        }

        /// <summary>
        /// 블록에서 사용할 기본 입력창을 동적으로 생성
        /// </summary>
        private void CreateInputField()
        {
            GameObject inputObj =
                new GameObject("ParameterInput");

            inputObj.transform.SetParent(
                transform,
                false
            );

            RectTransform inputRect =
                inputObj.AddComponent<RectTransform>();

            SetSingleInputLayout(inputRect);

            Image backgroundImage =
                inputObj.AddComponent<Image>();

            backgroundImage.color = Color.white;

            GameObject textObj =
                new GameObject("Text");

            textObj.transform.SetParent(
                inputObj.transform,
                false
            );

            RectTransform textRect =
                textObj.AddComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(5f, 5f);
            textRect.offsetMax = new Vector2(-5f, -5f);

            Text inputText =
                textObj.AddComponent<Text>();

            inputText.font =
                Resources.GetBuiltinResource<Font>(
                    "LegacyRuntime.ttf"
                );

            inputText.fontSize = 20;
            inputText.color = Color.black;
            inputText.alignment =
                TextAnchor.MiddleCenter;

            parameterInput =
                inputObj.AddComponent<InputField>();

            parameterInput.textComponent = inputText;

            parameterInput.contentType =
                InputField.ContentType.Standard;

            parameterInput.text = "1";
        }

        /// <summary>
        /// 첫 번째 입력창을 입력창 하나만 사용하는 기본 크기로 복구
        /// </summary>
        private void RestoreSingleInputLayout()
        {
            if (parameterInput == null)
            {
                return;
            }

            RectTransform inputRect =
                parameterInput.GetComponent<RectTransform>();

            if (inputRect != null)
            {
                SetSingleInputLayout(inputRect);
            }
        }

        /// <summary>
        /// 전달받은 입력창 RectTransform을 단일 입력창용 위치와 크기로 설정
        /// </summary>
        /// <param name="inputRect">배치를 설정할 입력창의 RectTransform</param>
        private void SetSingleInputLayout(
            RectTransform inputRect
        )
        {
            inputRect.anchorMin =
                new Vector2(0.2f, 0.1f);

            inputRect.anchorMax =
                new Vector2(0.8f, 0.4f);

            inputRect.offsetMin = Vector2.zero;
            inputRect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// 첫 번째 입력창의 문자열을 정수로 변환해 반환
        /// 변환할 수 없거나 입력창이 없으면 기본값 1을 반환
        /// </summary>
        /// <returns>첫 번째 입력창의 정수 값</returns>
        public int GetParameterValue()
        {
            if (
                parameterInput != null &&
                int.TryParse(
                    parameterInput.text,
                    out int value
                )
            )
            {
                return value;
            }

            return 1;
        }

        /// <summary>
        /// 두 번째 입력창의 문자열을 정수로 변환해 반환
        /// 변환할 수 없거나 입력창이 없으면 기본값 0을 반환
        /// </summary>
        /// <returns>두 번째 입력창의 정수 값</returns>
        public int GetParameterValue2()
        {
            if (
                parameterInput2 != null &&
                int.TryParse(
                    parameterInput2.text,
                    out int value
                )
            )
            {
                return value;
            }

            return 0;
        }

        /// <summary>
        /// 첫 번째 입력창에 입력된 문자열을 그대로 반환
        /// 입력창이 없으면 빈 문자열을 반환
        /// </summary>
        /// <returns>첫 번째 입력창의 문자열 값</returns>
        public string GetParameterStringValue()
        {
            if (parameterInput != null)
            {
                return parameterInput.text;
            }

            return string.Empty;
        }

        /// <summary>
        /// 첫 번째 입력창의 활성화 상태, 입력 형식 및 기본값을 설정
        /// </summary>
        /// <param name="defaultValue">입력창에 표시할 기본값</param>
        /// <param name="contentType">InputField에 적용할 입력 형식</param>
        private void SetPrimaryInput(
            string defaultValue,
            InputField.ContentType contentType
        )
        {
            if (parameterInput == null)
            {
                return;
            }

            parameterInput.gameObject.SetActive(true);
            parameterInput.contentType = contentType;
            parameterInput.text = defaultValue;
        }

        /// <summary>
        /// SetGender 블록에서 사용할 두 번째 입력창을 동적으로 생성
        /// 이미 생성되어 있다면 다시 활성화
        /// </summary>
        private void CreateSecondInputField()
        {
            if (parameterInput2 != null)
            {
                parameterInput2.gameObject.SetActive(true);
                return;
            }

            GameObject inputObj =
                new GameObject("ParameterInput2");

            inputObj.transform.SetParent(
                transform,
                false
            );

            RectTransform inputRect =
                inputObj.AddComponent<RectTransform>();

            inputRect.anchorMin =
                new Vector2(0.55f, 0.1f);

            inputRect.anchorMax =
                new Vector2(0.9f, 0.4f);

            inputRect.offsetMin = Vector2.zero;
            inputRect.offsetMax = Vector2.zero;

            Image backgroundImage =
                inputObj.AddComponent<Image>();

            backgroundImage.color = Color.white;

            GameObject textObj =
                new GameObject("Text");

            textObj.transform.SetParent(
                inputObj.transform,
                false
            );

            RectTransform textRect =
                textObj.AddComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(5f, 5f);
            textRect.offsetMax = new Vector2(-5f, -5f);

            Text inputText =
                textObj.AddComponent<Text>();

            inputText.font =
                Resources.GetBuiltinResource<Font>(
                    "LegacyRuntime.ttf"
                );

            inputText.fontSize = 20;
            inputText.color = Color.black;
            inputText.alignment =
                TextAnchor.MiddleCenter;

            parameterInput2 =
                inputObj.AddComponent<InputField>();

            parameterInput2.textComponent = inputText;

            parameterInput2.contentType =
                InputField.ContentType.IntegerNumber;

            parameterInput2.text = "1";
        }

        /// <summary>
        /// 포인터가 Slider, InputField, Scrollbar 또는 Dropdown 위에서 시작되었는지 확인
        /// 해당 UI 조작은 블록 이동으로 처리하지 않기 위해 사용
        /// </summary>
        /// <param name="eventData">현재 포인터 이벤트 정보</param>
        /// <returns>상호작용 가능한 UI 위라면 true, 아니면 false</returns>
        private bool IsPointerOverInteractiveControl(
            PointerEventData eventData
        )
        {
            GameObject pressedObject = null;

            if (
                eventData.pointerPressRaycast.gameObject != null
            )
            {
                pressedObject =
                    eventData.pointerPressRaycast.gameObject;
            }
            else if (
                eventData.pointerCurrentRaycast.gameObject != null
            )
            {
                pressedObject =
                    eventData.pointerCurrentRaycast.gameObject;
            }

            if (pressedObject == null)
            {
                return false;
            }

            if (
                pressedObject.GetComponentInParent<Slider>() != null
            )
            {
                return true;
            }

            if (
                pressedObject.GetComponentInParent<InputField>() != null
            )
            {
                return true;
            }

            if (
                pressedObject.GetComponentInParent<Scrollbar>() != null
            )
            {
                return true;
            }

            if (
                pressedObject.GetComponentInParent<Dropdown>() != null
            )
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// 드래그가 Slider 또는 InputField에서 시작되었는지 확인
        /// 해당 UI를 조작하는 동안 블록 전체가 이동하지 않도록 함
        /// </summary>
        /// <param name="eventData">현재 포인터 이벤트 정보</param>
        /// <returns>Slider 또는 InputField 위라면 true, 아니면 false</returns>
        private bool IsInteractiveUI(
            PointerEventData eventData
        )
        {
            GameObject targetObject =
                eventData.pointerPressRaycast.gameObject;

            if (targetObject == null)
            {
                targetObject =
                    eventData.pointerCurrentRaycast.gameObject;
            }

            if (targetObject == null)
            {
                return false;
            }

            Slider slider =
                targetObject.GetComponentInParent<Slider>();

            if (slider != null)
            {
                return true;
            }

            InputField inputField =
                targetObject.GetComponentInParent<InputField>();

            if (inputField != null)
            {
                return true;
            }

            return false;
        }
    }
}
