using UnityEngine;
using UnityEngine.SceneManagement;

namespace Simulation.UI
{
    public class ResultSceneExit : MonoBehaviour
    {
        public void GoToMainMenu()
        {
            SceneManager.LoadScene("MainMenu");
        }
    }
}
