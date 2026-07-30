using UnityEngine;
using UnityEngine.UI;

namespace NodeSystem
{
    public class PopulationGuestBlock : MonoBehaviour
    {
        [Header("Population")]
        [SerializeField]
        private int totalPopulation = 100;

        [Header("Saved Values")]
        [SerializeField]
        private float guestPercent = 30f;

        [SerializeField]
        private float malePercent = 50f;

        [SerializeField]
        private float spawnInterval = 5f;

        [Header("Sliders")]
        [Tooltip("전체 인구 중 손님으로 방문할 비율")]
        public Slider guestPercentSlider;

        [Tooltip("전체 손님 중 남성 비율")]
        public Slider malePercentSlider;

        [Tooltip("손님이 한 명씩 들어오는 시간 간격")]
        public Slider spawnIntervalSlider;

        [Header("Current Value Text")]
        public Text populationText;
        public Text guestPercentText;
        public Text malePercentText;
        public Text femalePercentText;
        public Text spawnIntervalText;

        [Header("Calculated Result Text")]
        public Text totalGuestText;
        public Text maleGuestText;
        public Text femaleGuestText;

        // 저장 및 GraphCompiler에서 사용할 실제 값
        public int TotalPopulation => totalPopulation;
        public float GuestPercent => guestPercent;
        public float MalePercent => malePercent;
        public float FemalePercent => 100f - malePercent;
        public float SpawnInterval => spawnInterval;

        private void Awake()
        {
            InitializeSliders();
            ApplySavedValuesToSliders();
        }

        private void OnEnable()
        {
            RegisterSliderEvents();
            ApplySavedValuesToSliders();
            UpdateResultUI();
        }

        private void OnDisable()
        {
            RemoveSliderEvents();
        }

        /// <summary>
        /// 각 슬라이더의 범위를 설정
        /// 값 자체는 저장된 필드 값을 사용
        /// </summary>
        private void InitializeSliders()
        {
            if (guestPercentSlider != null)
            {
                guestPercentSlider.minValue = 0f;
                guestPercentSlider.maxValue = 100f;
                guestPercentSlider.wholeNumbers = true;
            }

            if (malePercentSlider != null)
            {
                malePercentSlider.minValue = 0f;
                malePercentSlider.maxValue = 100f;
                malePercentSlider.wholeNumbers = true;
            }

            if (spawnIntervalSlider != null)
            {
                spawnIntervalSlider.minValue = 1f;
                spawnIntervalSlider.maxValue = 60f;
                spawnIntervalSlider.wholeNumbers = true;
            }

            ClampSavedValues();
        }

        /// <summary>
        /// 저장된 값을 슬라이더에 반영
        /// 이벤트를 발생시키지 않아 중복 갱신을 막음
        /// </summary>
        private void ApplySavedValuesToSliders()
        {
            ClampSavedValues();

            if (guestPercentSlider != null)
            {
                guestPercentSlider.SetValueWithoutNotify(
                    guestPercent
                );
            }

            if (malePercentSlider != null)
            {
                malePercentSlider.SetValueWithoutNotify(
                    malePercent
                );
            }

            if (spawnIntervalSlider != null)
            {
                spawnIntervalSlider.SetValueWithoutNotify(
                    spawnInterval
                );
            }
        }

        /// <summary>
        /// 저장값의 유효 범위를 보정
        /// </summary>
        private void ClampSavedValues()
        {
            totalPopulation =
                Mathf.Max(0, totalPopulation);

            guestPercent =
                Mathf.Clamp(guestPercent, 0f, 100f);

            malePercent =
                Mathf.Clamp(malePercent, 0f, 100f);

            spawnInterval =
                Mathf.Clamp(spawnInterval, 1f, 60f);
        }

        /// <summary>
        /// 슬라이더 이벤트 등록
        /// </summary>
        private void RegisterSliderEvents()
        {
            RemoveSliderEvents();

            if (guestPercentSlider != null)
            {
                guestPercentSlider.onValueChanged.AddListener(
                    OnGuestPercentChanged
                );
            }

            if (malePercentSlider != null)
            {
                malePercentSlider.onValueChanged.AddListener(
                    OnMalePercentChanged
                );
            }

            if (spawnIntervalSlider != null)
            {
                spawnIntervalSlider.onValueChanged.AddListener(
                    OnSpawnIntervalChanged
                );
            }
        }

        /// <summary>
        /// 슬라이더 이벤트 해제
        /// </summary>
        private void RemoveSliderEvents()
        {
            if (guestPercentSlider != null)
            {
                guestPercentSlider.onValueChanged.RemoveListener(
                    OnGuestPercentChanged
                );
            }

            if (malePercentSlider != null)
            {
                malePercentSlider.onValueChanged.RemoveListener(
                    OnMalePercentChanged
                );
            }

            if (spawnIntervalSlider != null)
            {
                spawnIntervalSlider.onValueChanged.RemoveListener(
                    OnSpawnIntervalChanged
                );
            }
        }

        private void OnGuestPercentChanged(float value)
        {
            guestPercent =
                Mathf.Clamp(value, 0f, 100f);

            UpdateResultUI();
        }

        private void OnMalePercentChanged(float value)
        {
            malePercent =
                Mathf.Clamp(value, 0f, 100f);

            UpdateResultUI();
        }

        private void OnSpawnIntervalChanged(float value)
        {
            spawnInterval =
                Mathf.Clamp(value, 1f, 60f);

            UpdateResultUI();
        }

        /// <summary>
        /// 전체 생성 손님 수 계산
        /// </summary>
        public int CalculateTotalGuestCount()
        {
            int result = Mathf.RoundToInt(
                totalPopulation *
                guestPercent /
                100f
            );

            return Mathf.Max(0, result);
        }

        /// <summary>
        /// 남성 손님 수 계산
        /// </summary>
        public int CalculateMaleGuestCount()
        {
            int totalGuestCount =
                CalculateTotalGuestCount();

            int result = Mathf.RoundToInt(
                totalGuestCount *
                malePercent /
                100f
            );

            return Mathf.Clamp(
                result,
                0,
                totalGuestCount
            );
        }

        /// <summary>
        /// 여성 손님 수 계산
        /// </summary>
        public int CalculateFemaleGuestCount()
        {
            int totalGuestCount =
                CalculateTotalGuestCount();

            int maleGuestCount =
                CalculateMaleGuestCount();

            return totalGuestCount - maleGuestCount;
        }

        /// <summary>
        /// 전체 인구만 변경
        /// </summary>
        public void SetTotalPopulation(
            int population
        )
        {
            totalPopulation =
                Mathf.Max(0, population);

            UpdateResultUI();
        }

        /// <summary>
        /// 기존 코드와의 호환용 설정 함수
        /// </summary>
        public void SetValues(
            int population,
            float newGuestPercent,
            float newMalePercent
        )
        {
            SetValues(
                population,
                newGuestPercent,
                newMalePercent,
                spawnInterval
            );
        }

        /// <summary>
        /// 저장값 또는 불러온 값을 한 번에 적용
        /// </summary>
        public void SetValues(
            int population,
            float newGuestPercent,
            float newMalePercent,
            float newSpawnInterval
        )
        {
            totalPopulation =
                Mathf.Max(0, population);

            guestPercent =
                Mathf.Clamp(
                    newGuestPercent,
                    0f,
                    100f
                );

            malePercent =
                Mathf.Clamp(
                    newMalePercent,
                    0f,
                    100f
                );

            spawnInterval =
                Mathf.Clamp(
                    newSpawnInterval,
                    1f,
                    60f
                );

            ApplySavedValuesToSliders();
            UpdateResultUI();
        }

        /// <summary>
        /// 저장 직전에 슬라이더 값을 실제 저장 필드에 동기화
        /// </summary>
        public void SyncValuesFromSliders()
        {
            if (guestPercentSlider != null)
            {
                guestPercent =
                    guestPercentSlider.value;
            }

            if (malePercentSlider != null)
            {
                malePercent =
                    malePercentSlider.value;
            }

            if (spawnIntervalSlider != null)
            {
                spawnInterval =
                    spawnIntervalSlider.value;
            }

            ClampSavedValues();
            UpdateResultUI();
        }

        /// <summary>
        /// 현재 설정값과 계산 결과를 화면에 표시
        /// </summary>
        private void UpdateResultUI()
        {
            int totalGuestCount =
                CalculateTotalGuestCount();

            int maleGuestCount =
                CalculateMaleGuestCount();

            int femaleGuestCount =
                CalculateFemaleGuestCount();

            if (populationText != null)
            {
                populationText.text =
                    $"전체 인구: {totalPopulation}명";
            }

            if (guestPercentText != null)
            {
                guestPercentText.text =
                    $"손님 비율: {guestPercent:0}%";
            }

            if (malePercentText != null)
            {
                malePercentText.text =
                    $"남성 비율: {malePercent:0}%";
            }

            if (femalePercentText != null)
            {
                femalePercentText.text =
                    $"여성 비율: {FemalePercent:0}%";
            }

            if (spawnIntervalText != null)
            {
                spawnIntervalText.text =
                    $"입장 간격: {spawnInterval:0}초";
            }

            if (totalGuestText != null)
            {
                totalGuestText.text =
                    $"총 손님: {totalGuestCount}명";
            }

            if (maleGuestText != null)
            {
                maleGuestText.text =
                    $"남성: {maleGuestCount}명";
            }

            if (femaleGuestText != null)
            {
                femaleGuestText.text =
                    $"여성: {femaleGuestCount}명";
            }
        }
    }
}