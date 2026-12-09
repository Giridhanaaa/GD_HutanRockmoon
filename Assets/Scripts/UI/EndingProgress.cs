using UnityEngine;

namespace Hutan.UI
{
    /// <summary>
    /// Menyimpan ending mana saja yang sudah didapat pemain (PlayerPrefs).
    /// Panggil <c>EndingProgress.Unlock(n)</c> dari gameplay saat pemain mencapai ending ke-n (mulai dari 1).
    /// </summary>
    public static class EndingProgress
    {
        private const string KeyPrefix = "Hutan.EndingUnlocked.";

        public static bool IsUnlocked(int endingNumber) =>
            PlayerPrefs.GetInt(KeyPrefix + endingNumber, 0) == 1;

        public static void Unlock(int endingNumber)
        {
            if (IsUnlocked(endingNumber)) return;
            PlayerPrefs.SetInt(KeyPrefix + endingNumber, 1);
            PlayerPrefs.Save();
        }

        public static void Lock(int endingNumber)
        {
            PlayerPrefs.DeleteKey(KeyPrefix + endingNumber);
            PlayerPrefs.Save();
        }

        private static int _requestedEnding;

        // Domain reload dimatikan di Enter Play Mode Options, jadi nilai static harus di-reset tiap Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRequest() => _requestedEnding = 0;

        /// <summary>
        /// Membuka ending ke-n dan memintanya diputar sebagai visual novel saat Main Menu dimuat
        /// (mis. bad ending ketika pemain tertangkap hantu). Diputar oleh <see cref="EndingGallery"/>.
        /// </summary>
        public static void Request(int endingNumber)
        {
            Unlock(endingNumber);
            _requestedEnding = endingNumber;
        }

        /// <summary>Mengambil nomor ending yang diminta (mulai dari 1), atau 0 bila tidak ada.</summary>
        public static int TakeRequest()
        {
            int endingNumber = _requestedEnding;
            _requestedEnding = 0;
            return endingNumber;
        }
    }
}
