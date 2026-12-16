using System;
using System.Collections;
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
    /// Pindah menu ↔ galeri memakai transisi "lampu padam": isi layar lama padam berkedip, lampu mati,
    /// lalu lampu menyala lagi dan isi layar baru berkedip menyala satu per satu.
    /// </summary>
    public sealed class EndingGallery : MonoBehaviour
    {
        private static readonly Vector2 MenuDrift = new Vector2(-40f, 0f);
        private static readonly Vector2 HeaderDrift = new Vector2(0f, 20f);
        private static readonly Vector2 SlotDrift = new Vector2(0f, -20f);
        private static readonly Vector2 BackDrift = new Vector2(-30f, 0f);

        [Header("Panel")]
        [SerializeField] private GameObject _galleryPanel;
        [Tooltip("Objek menu utama yang disembunyikan selama galeri terbuka (judul, tombol, dll).")]
        [SerializeField] private GameObject[] _hideWhileOpen = Array.Empty<GameObject>();
        [Tooltip("Judul galeri (Title Box). Hurufnya muncul acak sambil berkedip saat galeri dibuka.")]
        [SerializeField] private RectTransform _header;
        [SerializeField] private Button _backButton;

        [Header("Slot (urutan = nomor ending 1, 2, 3, ...)")]
        [SerializeField] private Button[] _slots = Array.Empty<Button>();
        [SerializeField] private TMP_Text[] _slotLabels = Array.Empty<TMP_Text>();
        [SerializeField] private Color _unlockedColor = new Color(0.85f, 0.06f, 0.06f, 1f);
        [SerializeField] private Color _lockedColor = new Color(0.32f, 0.32f, 0.32f, 1f);

        [Header("Cutscene Ending")]
        [SerializeField] private CutsceneController _viewer;
        [SerializeField] private EndingEntry[] _endings = Array.Empty<EndingEntry>();

        [Header("Animasi")]
        [Tooltip("Matikan untuk membuka/menutup galeri tanpa animasi.")]
        [SerializeField] private bool _animate = true;
        [Tooltip("Pengali kecepatan animasi (2 = dua kali lebih cepat).")]
        [SerializeField, Min(0.1f)] private float _animationSpeed = 1f;
        [Tooltip("Opsional. Dipakai untuk efek lampu padam saat pindah menu ↔ galeri. Dicari otomatis di canvas galeri bila kosong.")]
        [SerializeField] private MainMenuAnimator _menuAnimator;

        [Header("Prototype")]
        [Tooltip("Buka semua ending tanpa perlu mendapatkannya di gameplay. Matikan untuk rilis.")]
        [SerializeField] private bool _unlockAll = true;

        private UIMotion _panelMotion;
        private UIMotion _headerMotion;
        private UIMotion _backMotion;
        private UIMotion[] _slotMotions = Array.Empty<UIMotion>();
        private UIMotion[] _menuMotions = Array.Empty<UIMotion>();
        private HorrorTitle _headerTitle;
        private Coroutine _transition;

        private bool IsOpen => _galleryPanel != null && _galleryPanel.activeSelf;

        private void Awake()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                int endingIndex = i;
                if (_slots[i] != null) _slots[i].onClick.AddListener(() => PlayEnding(endingIndex));
            }
            if (_backButton != null) _backButton.onClick.AddListener(Close);
            if (_galleryPanel != null) _galleryPanel.SetActive(false);

            _panelMotion = UIMotion.Of(_galleryPanel);
            _headerMotion = UIMotion.Of(_header);
            _backMotion = UIMotion.Of(_backButton);
            _slotMotions = Array.ConvertAll(_slots, slot => UIMotion.Of(slot));
            _menuMotions = Array.ConvertAll(_hideWhileOpen, go => UIMotion.Of(go));

            if (_menuAnimator == null && _galleryPanel != null)
                _menuAnimator = _galleryPanel.GetComponentInParent<MainMenuAnimator>(true);

            var headerText = _header != null ? _header.GetComponentInChildren<TMP_Text>(true) : null;
            if (headerText != null && !headerText.TryGetComponent(out _headerTitle))
            {
                _headerTitle = headerText.gameObject.AddComponent<HorrorTitle>();
                _headerTitle.Configure(1.2f, true, new Vector2(5f, 10f));
            }
        }

        private void Start()
        {
            // Ending yang diminta dari gameplay (mis. bad ending setelah tertangkap hantu) langsung diputar.
            int requested = EndingProgress.TakeRequest();
            if (requested > 0) PlayEnding(requested - 1);
        }

        private void Update()
        {
            if (_transition != null || !IsOpen) return;
            if (_viewer != null && _viewer.IsPlaying) return;
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public void Open()
        {
            if (_transition != null || IsOpen) return;
            if (_animate)
            {
                _transition = StartCoroutine(OpenRoutine());
                return;
            }
            SetMenuVisible(false);
            if (_galleryPanel != null) _galleryPanel.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            if (_transition != null || !IsOpen) return;
            if (_animate)
            {
                _transition = StartCoroutine(CloseRoutine());
                return;
            }
            _galleryPanel.SetActive(false);
            SetMenuVisible(true);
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

        private IEnumerator OpenRoutine()
        {
            float k = 1f / _animationSpeed;
            var screen = _menuAnimator;

            // 1) Tombol menu padam berkedip satu per satu, lalu lampu mati.
            float end = 0f;
            for (int i = 0; i < _menuMotions.Length; i++)
            {
                var motion = _menuMotions[i];
                if (motion == null || !motion.gameObject.activeInHierarchy) continue;
                motion.Blocks = false;
                end = Mathf.Max(end, PlayOut(motion, new UIPose(MenuDrift, 0f), 0.3f * k, i * 0.04f * k));
            }
            yield return Darken(screen, end, k);
            SetMenuVisible(false);

            // 2) Dalam gelap galeri disiapkan. Lampu menyala lagi, lalu judul, slot, dan tombol kembali
            //    berkedip menyala satu per satu.
            if (_galleryPanel != null) _galleryPanel.SetActive(true);
            Refresh();
            if (_panelMotion != null)
            {
                _panelMotion.Snap(UIPose.Home);
                _panelMotion.Blocks = false;
            }
            float hold = screen != null ? 0.15f * k : 0f;
            if (screen == null) PlayIn(_panelMotion, new UIPose(Vector2.zero, 0f), 0.3f * k, 0f, flicker: false);

            end = PlayIn(_headerMotion, new UIPose(HeaderDrift, 0f), 0.5f * k, hold + 0.1f * k);
            if (_headerTitle != null)
            {
                _headerTitle.Reveal(0.8f * k, hold + 0.15f * k);
                end = Mathf.Max(end, hold + 0.95f * k);
            }
            for (int i = 0; i < _slotMotions.Length; i++)
                end = Mathf.Max(end, PlayIn(_slotMotions[i], new UIPose(SlotDrift, 0f, 0.96f), 0.45f * k, hold + (0.3f + i * 0.12f) * k));
            end = Mathf.Max(end, PlayIn(_backMotion, new UIPose(BackDrift, 0f), 0.4f * k, hold + 0.6f * k));

            if (screen != null)
            {
                yield return UITween.Wait(hold);
                StartCoroutine(screen.LightsOn(0.5f * k));
                end -= hold;
            }
            yield return UITween.Wait(end);

            if (_panelMotion != null) _panelMotion.Blocks = true;
            _transition = null;
        }

        private IEnumerator CloseRoutine()
        {
            float k = 1f / _animationSpeed;
            var screen = _menuAnimator;
            if (_panelMotion != null) _panelMotion.Blocks = false;

            // 1) Isi galeri padam berkedip, lalu lampu mati.
            float end = 0f;
            for (int i = 0; i < _slotMotions.Length; i++)
                end = Mathf.Max(end, PlayOut(_slotMotions[i], new UIPose(SlotDrift, 0f, 0.96f), 0.3f * k, i * 0.03f * k));
            end = Mathf.Max(end, PlayOut(_headerMotion, new UIPose(HeaderDrift, 0f), 0.3f * k, 0f));
            end = Mathf.Max(end, PlayOut(_backMotion, new UIPose(BackDrift, 0f), 0.3f * k, 0f));
            if (screen == null)
                end = Mathf.Max(end, PlayOut(_panelMotion, new UIPose(Vector2.zero, 0f), 0.3f * k, 0.08f * k, flicker: false));
            yield return Darken(screen, end, k);

            if (_galleryPanel != null) _galleryPanel.SetActive(false);
            ResetPanelPoses();

            // 2) Dalam gelap menu dikembalikan. Lampu menyala, judul muncul lagi huruf demi huruf,
            //    tombol berkedip menyala satu per satu dan bisa diklik begitu menyala penuh.
            SetMenuVisible(true);
            float hold = screen != null ? 0.15f * k : 0f;
            end = 0f;
            for (int i = 0; i < _menuMotions.Length; i++)
            {
                var motion = _menuMotions[i];
                if (motion == null) continue;
                motion.Blocks = false;
                end = Mathf.Max(end, motion.Play(this, new UIPose(MenuDrift, 0f), UIPose.Home, 0.5f * k,
                    hold + (0.15f + i * 0.1f) * k, UITween.OutCubic, flicker: true, onDone: () => motion.Blocks = true));
            }
            foreach (var go in _hideWhileOpen)
                if (go != null && go.TryGetComponent(out HorrorTitle title)) title.Reveal(0.8f * k, hold + 0.1f * k);

            if (screen != null)
            {
                yield return UITween.Wait(hold);
                StartCoroutine(screen.LightsOn(0.5f * k));
                end -= hold;
            }
            yield return UITween.Wait(end);
            _transition = null;
        }

        /// <summary>Menunggu animasi keluar selesai sambil mematikan lampu (bila ada <see cref="MainMenuAnimator"/>).</summary>
        private static IEnumerator Darken(MainMenuAnimator screen, float animationEnd, float k)
        {
            if (screen == null)
            {
                yield return UITween.Wait(animationEnd);
                yield break;
            }
            float lead = 0.1f * k;
            float lightsOut = 0.35f * k;
            yield return UITween.Wait(lead);
            yield return screen.LightsOut(lightsOut);
            float remaining = animationEnd - lead - lightsOut;
            if (remaining > 0f) yield return UITween.Wait(remaining);
        }

        private void ResetPanelPoses()
        {
            if (_panelMotion != null)
            {
                _panelMotion.Snap(UIPose.Home);
                _panelMotion.Blocks = true;
            }
            if (_headerMotion != null) _headerMotion.Snap(UIPose.Home);
            if (_backMotion != null) _backMotion.Snap(UIPose.Home);
            foreach (var motion in _slotMotions) if (motion != null) motion.Snap(UIPose.Home);
        }

        private float PlayIn(UIMotion motion, UIPose from, float duration, float delay, bool flicker = true)
            => motion == null ? 0f : motion.Play(this, from, UIPose.Home, duration, delay, UITween.OutCubic, flicker);

        private float PlayOut(UIMotion motion, UIPose to, float duration, float delay, bool flicker = true)
            => motion == null ? 0f : motion.PlayTo(this, to, duration, delay, UITween.InQuad, flicker);

        private void SetMenuVisible(bool visible)
        {
            foreach (var go in _hideWhileOpen) if (go != null) go.SetActive(visible);
        }
    }
}
