using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 응대 체험에서 쓰는 물건 모델 목록입니다. Resources/HospitalityPropSet 에 두면 시뮬레이션이 불러 씁니다.
    /// 비어 있으면 기본 도형(원기둥·상자)으로 대신 그립니다.
    /// </summary>
    [CreateAssetMenu(fileName = "HospitalityPropSet", menuName = "Simulation/Hospitality Prop Set")]
    public sealed class HospitalityPropSet : ScriptableObject
    {
        public const string ResourcePath = "HospitalityPropSet";

        [Tooltip("물컵 모델(예: SM_Glass_01_URP)")]
        public GameObject waterGlassPrefab;

        [Tooltip("물컵 크기 배율")]
        public float waterGlassScale = 0.7f;

        [Tooltip("큰 물병 모델. 비우면 기본 도형으로 만듭니다.")]
        public GameObject waterPitcherPrefab;

        [Tooltip("물을 나르는 쟁반 모델(예: SM_Food_Tray_02_URP)")]
        public GameObject trayPrefab;

        [Tooltip("쟁반 크기 배율")]
        public float trayScale = 1f;

        [Tooltip("테이블 닦는 행주 모델. 비우면 접힌 천 모양을 기본 도형으로 만듭니다.")]
        public GameObject towelPrefab;
    }
}
