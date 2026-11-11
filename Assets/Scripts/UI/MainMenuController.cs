using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hutan.UI
{
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string GameScenePath = "Assets/NatureStarterKit2/Scene/Hutan.unity";

        public void StartGame()
        {
            var sceneIndex = SceneUtility.GetBuildIndexByScenePath(GameScenePath);
            if (sceneIndex < 0)
            {
                Debug.LogError($"Scene permainan '{GameScenePath}' belum tersedia di Build Settings.");
                return;
            }

            SceneManager.LoadScene(sceneIndex);
        }

        public void OpenGallery()
        {
            Debug.LogWarning("Galeri belum tersedia.");
        }

        public void OpenDonation()
        {
            Debug.LogWarning("Halaman donasi belum tersedia.");
        }

        public void ExitGame()
        {
            Application.Quit();
        }
    }
}
