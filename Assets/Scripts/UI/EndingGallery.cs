using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hutan.UI
{
    /// <summary>Data satu ending: halaman-halaman cutscene yang diputar dari galeri.</summary>
    [Serializable]
    public sealed class EndingEntry
    {
        [Tooltip("Nama ending (hanya untuk penanda di Inspector).")]
        public string Title;
        public CutsceneSlide[] Slides = Array.Empty<CutsceneSlide>();
    }

    /// <summary>
    /// Panel "GALERI ENDING": slot bernomor. Slot yang sudah terbuka berwarna merah dan
    /// memutar cutscene ending-nya; slot terkunci berwarna abu-abu dan tidak bisa diklik.
    /// </summary>
    public sealed class EndingGallery : MonoBehaviour
    {
        [Header("Panel")]
        [SerializeField] private GameObject _galleryPanel;
        [Tooltip("Objek menu utama yang disembunyikan selama galeri terbuka (judul, tombol, dll).")]
        [SerializeField] private GameObject[] _hideWhileOpen = Array.Empty<GameObject>();
        [SerializeField] private Button _backButton;

        [Header("Slot (urutan = nomor ending 1, 2, 3, ...)")]
        [SerializeField] private Button[] _slots = Array.Empty<Button>();
        [SerializeField] private TMP_Text[] _slotLabels = Array.Empty<TMP_Text>();
        [SerializeField] private Color _unlockedColor = new Color(0.85f, 0.06f, 0.06f, 1f);
        [SerializeField] private Color _lockedColor = new Color(0.32f, 0.32f, 0.32f, 1f);

        [Header("Cutscene Ending")]
        [SerializeField] private CutsceneController _viewer;
        [SerializeField] private EndingEntry[] _endings = Array.Empty<EndingEntry>();

        [Header("Prototype")]
        [Tooltip("Buka semua ending tanpa perlu mendapatkannya di gameplay. Matikan untuk rilis.")]
        [SerializeField] private bool _unlockAll = true;

        private void Awake()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                int endingIndex = i;
                if (_slots[i] != null) _slots[i].onClick.AddListener(() => PlayEnding(endingIndex));
            }
            if (_backButton != null) _backButton.onClick.AddListener(Close);
            if (_galleryPanel != null) _galleryPanel.SetActive(false);
        }

        private void Start()
        {
            // Ending yang diminta dari gameplay (mis. bad ending setelah tertangkap hantu) langsung diputar.
            int requested = EndingProgress.TakeRequest();
            if (requested > 0) PlayEnding(requested - 1);
        }

        private void Update()
        {
            if (_galleryPanel == null || !_galleryPanel.activeSelf) return;
            if (_viewer != null && _viewer.IsPlaying) return;
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public void Open()
        {
            foreach (var go in _hideWhileOpen) if (go != null) go.SetActive(false);
            if (_galleryPanel != null) _galleryPanel.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            if (_galleryPanel != null) _galleryPanel.SetActive(false);
            foreach (var go in _hideWhileOpen) if (go != null) go.SetActive(true);
        }

        public bool IsUnlocked(int endingIndex) => _unlockAll || EndingProgress.IsUnlocked(endingIndex + 1);

        public void Refresh()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                bool unlocked = IsUnlocked(i) && i < _endings.Length;
                if (_slots[i] != null) _slots[i].interactable = unlocked;
                if (i < _slotLabels.Length && _slotLabels[i] != null)
                    _slotLabels[i].color = unlocked ? _unlockedColor : _lockedColor;
            }
        }

        public void PlayEnding(int endingIndex)
        {
            if (_viewer == null || endingIndex < 0 || endingIndex >= _endings.Length) return;
            if (!IsUnlocked(endingIndex)) return;
            _viewer.Play(_endings[endingIndex].Slides);
        }
    }
}
