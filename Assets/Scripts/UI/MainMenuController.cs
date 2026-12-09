using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hutan.UI
{
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string CutsceneScenePath = "Assets/Scenes/Cutscene.unity";
        private const string GameScenePath = "Assets/NatureStarterKit2/Scene/Hutan.unity";

        public void StartGame()
        {
            // Tombol MULAI -> cutscene pembuka -> gameplay (CutsceneController memuat scene Hutan).
            var sceneIndex = SceneUtility.GetBuildIndexByScenePath(CutsceneScenePath);
            if (sceneIndex < 0)
            {
                Debug.LogWarning($"Scene cutscene '{CutsceneScenePath}' belum ada di Build Settings, langsung ke gameplay.");
                sceneIndex = SceneUtility.GetBuildIndexByScenePath(GameScenePath);
            }
            if (sceneIndex < 0)
            {
                Debug.LogError($"Scene permainan '{GameScenePath}' belum tersedia di Build Settings.");
                return;
            }

            SceneManager.LoadScene(sceneIndex);
        }

        [SerializeField] private EndingGallery _gallery;

        public void OpenGallery()
        {
            if (_gallery == null)
            {
                Debug.LogWarning("Galeri ending belum dihubungkan ke Main Menu Controller.");
                return;
            }
            _gallery.Open();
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
