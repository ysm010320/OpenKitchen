using TMPro;
using UnityEngine;

namespace Simulation
{
    /// <summary>위자드에서 입력한 가게 이름을 간판에 표시합니다.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class RestaurantSignText : MonoBehaviour
    {
        [SerializeField] private string fallbackName = "식당";

        private void Start()
        {
            string saved = PlayerPrefs.GetString(
                BlockEditorRestaurantProfile.RestaurantNameKey, fallbackName);
            GetComponent<TMP_Text>().text =
                string.IsNullOrWhiteSpace(saved) ? fallbackName : saved;
        }
    }
}
