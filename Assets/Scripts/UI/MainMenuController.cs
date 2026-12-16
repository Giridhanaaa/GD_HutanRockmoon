using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hutan.UI
{
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string CutsceneScenePath = "Assets/Scenes/Cutscene.unity";
        private const string GameScenePath = "Assets/NatureStarterKit2/Scene/Hutan.unity";

        [SerializeField] private EndingGallery _gallery;
        [Tooltip("Opsional. Animasi keluar diputar sebelum pindah scene atau keluar game.")]
        [SerializeField] private MainMenuAnimator _animator;

        private bool _leaving;

        public void StartGame()
        {
            if (_leaving) return;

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

            Leave(() => SceneManager.LoadScene(sceneIndex));
        }

        public void OpenGallery()
        {
            if (_leaving) return;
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
            Leave(Quit);
        }

        private void Leave(Action then)
        {
            if (_leaving) return;
            _leaving = true;
            if (_animator != null) _animator.PlayOutro(then);
            else then();
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            // Application.Quit tidak berpengaruh di Editor; hentikan Play Mode agar tombol KELUAR terasa bekerja.
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
