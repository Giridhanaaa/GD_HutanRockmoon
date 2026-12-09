using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hutan.UI
{
    /// <summary>Satu halaman cutscene ala visual novel: gambar + nama pembicara + teks.</summary>
    [Serializable]
    public sealed class CutsceneSlide
    {
        [Tooltip("Gambar latar halaman ini. Texture harus di-import sebagai 'Sprite (2D and UI)'.")]
        public Sprite Image;
        [Tooltip("Nama pembicara. Kosongkan untuk narasi (kotak nama disembunyikan).")]
        public string Speaker;
        [Tooltip("Isi dialog. Jika Speaker dan Text kosong, kotak dialog disembunyikan (jika Dialogue Root diisi).")]
        [TextArea(2, 6)]
        public string Text;
    }

    /// <summary>
    /// Menampilkan urutan gambar + dialog. Tombol Next (Space/Enter) menyelesaikan
    /// ketikan teks lalu pindah halaman; tombol Skip (Esc) mengakhiri cutscene.
    /// Saat selesai: memuat scene gameplay, atau (jika Load Scene On Finish mati)
    /// menutup tampilan dan memanggil event <see cref="Finished"/> — dipakai galeri ending.
    /// </summary>
    public sealed class CutsceneController : MonoBehaviour
    {
        [Header("Isi Cutscene")]
        [SerializeField] private CutsceneSlide[] _slides = Array.Empty<CutsceneSlide>();

        [Header("Referensi UI")]
        [Tooltip("Opsional. Objek yang diaktifkan saat cutscene diputar dan dimatikan saat selesai.")]
        [SerializeField] private GameObject _root;
        [SerializeField] private Image _image;
        [Tooltip("Opsional. Kotak dialog; disembunyikan pada halaman tanpa Speaker dan Text.")]
        [SerializeField] private GameObject _dialogueRoot;
        [SerializeField] private GameObject _speakerRoot;
        [SerializeField] private TMP_Text _speaker;
        [SerializeField] private TMP_Text _text;
        [SerializeField] private Button _nextButton;
        [SerializeField] private Button _skipButton;
        [SerializeField] private TMP_Text _nextLabel;
        [Tooltip("Overlay hitam untuk fade masuk/keluar.")]
        [SerializeField] private CanvasGroup _fader;

        [Header("Pengaturan")]
        [Tooltip("Putar otomatis saat scene dimulai. Matikan jika diputar lewat kode (galeri).")]
        [SerializeField] private bool _playOnStart = true;
        [Tooltip("Muat Game Scene Path saat selesai. Matikan untuk sekadar menutup cutscene.")]
        [SerializeField] private bool _loadSceneOnFinish = true;
        [SerializeField, Min(1f)] private float _charactersPerSecond = 45f;
        [SerializeField, Min(0f)] private float _fadeDuration = 0.35f;
        [SerializeField] private string _nextLabelText = "LANJUT";
        [SerializeField] private string _finishLabelText = "MULAI";
        [SerializeField] private string _gameScenePath = "Assets/NatureStarterKit2/Scene/Hutan.unity";

        /// <summary>Dipanggil saat cutscene ditutup tanpa memuat scene.</summary>
        public event Action Finished;

        public bool IsPlaying { get; private set; }

        private int _index = -1;
        private Coroutine _typing;
        private bool _busy;
        private bool _leaving;

        private void Awake()
        {
            if (_nextButton != null) _nextButton.onClick.AddListener(Next);
            if (_skipButton != null) _skipButton.onClick.AddListener(Skip);
        }

        private void Start()
        {
            if (_playOnStart) Play(_slides);
            else if (_root != null && !IsPlaying) _root.SetActive(false);
        }

        /// <summary>Memutar daftar halaman dari awal.</summary>
        public void Play(CutsceneSlide[] slides)
        {
            StopAllCoroutines();
            _slides = slides ?? Array.Empty<CutsceneSlide>();
            _index = -1;
            _typing = null;
            _busy = false;
            _leaving = false;
            IsPlaying = true;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;

            if (_root != null) _root.SetActive(true);

            if (_slides.Length == 0)
            {
                Close();
                return;
            }

            StartCoroutine(PlayRoutine());
        }

        private IEnumerator PlayRoutine()
        {
            if (_fader != null) _fader.alpha = 1f;
            ShowSlide(0);
            yield return Fade(1f, 0f);
        }

        private void Update()
        {
            if (!IsPlaying || _leaving) return;
            if (Input.GetKeyDown(KeyCode.Escape)) Skip();
            else if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                     Input.GetKeyDown(KeyCode.KeypadEnter)) Next();
        }

        public void Next()
        {
            // Lepas seleksi tombol agar Space/Enter tidak memicu klik tombol + Update sekaligus.
            ClearSelection();
            if (!IsPlaying || _leaving || _busy) return;

            if (_typing != null)
            {
                FinishTyping();
                return;
            }

            if (_index + 1 >= _slides.Length) Skip();
            else StartCoroutine(TransitionTo(_index + 1));
        }

        public void Skip()
        {
            ClearSelection();
            if (!IsPlaying || _leaving) return;
            _leaving = true;
            StopAllCoroutines();
            StartCoroutine(LeaveRoutine());
        }

        private static void ClearSelection()
        {
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem != null) eventSystem.SetSelectedGameObject(null);
        }

        private IEnumerator TransitionTo(int index)
        {
            _busy = true;
            bool imageChanges = _slides[index].Image != _slides[_index].Image;
            if (imageChanges) yield return Fade(0f, 1f);
            ShowSlide(index);
            if (imageChanges) yield return Fade(1f, 0f);
            _busy = false;
        }

        private void ShowSlide(int index)
        {
            _index = index;
            var slide = _slides[index];

            if (_image != null)
            {
                _image.sprite = slide.Image;
                _image.enabled = slide.Image != null;
            }

            bool hasSpeaker = !string.IsNullOrWhiteSpace(slide.Speaker);
            bool hasText = !string.IsNullOrWhiteSpace(slide.Text);
            if (_dialogueRoot != null) _dialogueRoot.SetActive(hasSpeaker || hasText);
            if (_speakerRoot != null) _speakerRoot.SetActive(hasSpeaker);
            if (_speaker != null) _speaker.text = hasSpeaker ? slide.Speaker : string.Empty;

            if (_nextLabel != null)
                _nextLabel.text = index == _slides.Length - 1 ? _finishLabelText : _nextLabelText;

            if (_text != null)
            {
                _text.text = slide.Text ?? string.Empty;
                if (hasText)
                {
                    _text.maxVisibleCharacters = 0;
                    _typing = StartCoroutine(TypeText());
                }
            }
        }

        private IEnumerator TypeText()
        {
            _text.ForceMeshUpdate();
            int total = _text.textInfo.characterCount;
            float shown = 0f;
            while (shown < total)
            {
                shown += _charactersPerSecond * Time.unscaledDeltaTime;
                _text.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
                yield return null;
            }
            _typing = null;
        }

        private void FinishTyping()
        {
            if (_typing != null) StopCoroutine(_typing);
            _typing = null;
            if (_text != null) _text.maxVisibleCharacters = int.MaxValue;
        }

        private IEnumerator LeaveRoutine()
        {
            yield return Fade(_fader != null ? _fader.alpha : 0f, 1f);
            Close();
        }

        private void Close()
        {
            if (_loadSceneOnFinish)
            {
                LoadGame();
                return;
            }

            IsPlaying = false;
            _leaving = false;
            _typing = null;
            if (_fader != null)
            {
                _fader.alpha = 0f;
                _fader.blocksRaycasts = false;
            }
            if (_root != null) _root.SetActive(false);
            Finished?.Invoke();
        }

        private IEnumerator Fade(float from, float to)
        {
            if (_fader == null || _fadeDuration <= 0f)
            {
                if (_fader != null) _fader.alpha = to;
                yield break;
            }

            _fader.blocksRaycasts = true;
            for (float t = 0f; t < _fadeDuration; t += Time.unscaledDeltaTime)
            {
                _fader.alpha = Mathf.Lerp(from, to, t / _fadeDuration);
                yield return null;
            }
            _fader.alpha = to;
            _fader.blocksRaycasts = to > 0.01f;
        }

        private void LoadGame()
        {
            var sceneIndex = SceneUtility.GetBuildIndexByScenePath(_gameScenePath);
            if (sceneIndex < 0)
            {
                Debug.LogError($"Scene permainan '{_gameScenePath}' belum tersedia di Build Settings.");
                return;
            }
            SceneManager.LoadScene(sceneIndex);
        }
    }
}
