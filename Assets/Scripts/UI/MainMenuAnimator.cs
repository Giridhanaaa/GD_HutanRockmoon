using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Hutan.UI
{
    /// <summary>
    /// Animasi menu utama bernuansa horor.
    /// Masuk: layar gelap sejenak, lampu menyala tersendat-sendat, huruf judul muncul acak sambil
    /// berkedip, lalu tombol berkedip menyala satu per satu.
    /// Selama di menu: huruf judul bergetar dan sesekali glitch, lampu sesekali berkedip, tepi layar
    /// gelap berdenyut seperti detak jantung, dan latar bergerak pelan.
    /// Keluar (<see cref="PlayOutro"/>): detak jantung makin cepat, tepi layar menutup, tombol padam,
    /// lalu lampu mati total sebelum pindah scene atau keluar game.
    /// <see cref="LightsOut"/> / <see cref="LightsOn"/> dipakai galeri untuk transisi "lampu padam".
    /// </summary>
    public sealed class MainMenuAnimator : MonoBehaviour
    {
        [Header("Elemen")]
        [SerializeField] private RectTransform _title;
        [Tooltip("Tombol menu, urut dari atas ke bawah (urutan muncul).")]
        [SerializeField] private RectTransform[] _items = Array.Empty<RectTransform>();
        [SerializeField] private RectTransform _background;

        [Header("Masuk")]
        [SerializeField] private bool _playIntro = true;
        [Tooltip("Lama lampu menyala tersendat-sendat saat menu dibuka.")]
        [SerializeField, Min(0.1f)] private float _lightsOnDuration = 1.2f;
        [Tooltip("Lama huruf judul muncul satu per satu.")]
        [SerializeField, Min(0.1f)] private float _titleRevealDuration = 1.4f;
        [Tooltip("Tombol bergeser dari posisi ini (relatif) sambil berkedip menyala.")]
        [SerializeField] private Vector2 _itemDrift = new Vector2(-40f, 0f);
        [SerializeField, Min(0.05f)] private float _itemFlickerDuration = 0.6f;
        [Tooltip("Jeda antar tombol saat menyala berurutan.")]
        [SerializeField, Min(0f)] private float _itemInterval = 0.15f;

        [Header("Lampu Berkedip")]
        [SerializeField] private bool _lampFlicker = true;
        [Tooltip("Jeda acak (detik) antar kedipan lampu.")]
        [SerializeField] private Vector2 _lampFlickerInterval = new Vector2(6f, 14f);

        [Header("Tepi Gelap & Detak Jantung")]
        [SerializeField] private Color _vignetteColor = new Color(0.06f, 0f, 0f, 1f);
        [Tooltip("Kepekatan tepi layar (0 = mati, 1 = sangat gelap).")]
        [SerializeField, Range(0f, 1f)] private float _vignetteStrength = 0.75f;
        [Tooltip("Lama satu detak jantung (detik).")]
        [SerializeField, Min(0.3f)] private float _heartbeatPeriod = 1.6f;
        [Tooltip("Seberapa kuat tepi layar berdenyut mengikuti detak.")]
        [SerializeField, Range(0f, 1f)] private float _heartbeatStrength = 0.25f;

        [Header("Latar")]
        [Tooltip("Seberapa besar latar membesar (0.06 = 6%). 0 = mati.")]
        [SerializeField, Min(0f)] private float _backgroundZoom = 0.06f;
        [Tooltip("Lama satu siklus membesar-mengecil (detik).")]
        [SerializeField, Min(1f)] private float _backgroundPeriod = 24f;
        [Tooltip("Ayunan pelan latar (piksel).")]
        [SerializeField, Min(0f)] private float _backgroundSway = 6f;

        [Header("Judul")]
        [Tooltip("Getaran tiap huruf judul (piksel).")]
        [SerializeField, Min(0f)] private float _titleTremble = 1.6f;
        [SerializeField] private bool _titleGlitch = true;
        [SerializeField] private Vector2 _titleGlitchInterval = new Vector2(4f, 9f);

        [Header("Tombol")]
        [Tooltip("Pasang efek hover/klik ke semua tombol di canvas ini secara otomatis.")]
        [SerializeField] private bool _addButtonFx = true;
        [SerializeField] private float _hoverScale = 1.04f;
        [Tooltip("Geseran tombol menu saat kursor di atasnya.")]
        [SerializeField] private Vector2 _menuHoverOffset = new Vector2(14f, 0f);
        [Tooltip("Getaran tombol (piksel) saat kursor di atasnya.")]
        [SerializeField, Min(0f)] private float _buttonTremble = 1.5f;

        private UIMotion _titleMotion;
        private UIMotion _backgroundMotion;
        private UIMotion[] _itemMotions = Array.Empty<UIMotion>();
        private HorrorTitle _horrorTitle;
        private Image _fader;
        private Image _vignette;
        private Sprite _vignetteSprite;
        private float _startTime;
        private float _beatPhase;
        private float _tension;
        private float _vignetteBoost;
        private bool _screenBusy;
        private int _screenToken;
        private bool _leaving;

        private void Awake()
        {
            _titleMotion = UIMotion.Of(_title);
            _backgroundMotion = UIMotion.Of(_background);
            _itemMotions = Array.ConvertAll(_items, item => UIMotion.Of(item));

            if (_title != null && _title.TryGetComponent(out TMP_Text _))
            {
                if (!_title.TryGetComponent(out _horrorTitle)) _horrorTitle = _title.gameObject.AddComponent<HorrorTitle>();
                _horrorTitle.Configure(_titleTremble, _titleGlitch, _titleGlitchInterval);
            }

            var canvas = GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.transform : transform;
            _vignette = CreateVignette(root);
            _fader = CreateOverlay("Screen Fader", root, null, Color.black);
            _fader.transform.SetAsLastSibling();
            if (_addButtonFx) AddButtonFx(root);
        }

        private void Start()
        {
            _startTime = Time.unscaledTime;
            if (_playIntro)
            {
                StartCoroutine(IntroRoutine());
                return;
            }
            SetFader(0f);
            StartCoroutine(LampFlickerRoutine());
        }

        private void Update()
        {
            UpdateBackground();
            UpdateVignette(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (_vignetteSprite == null) return;
            Destroy(_vignetteSprite.texture);
            Destroy(_vignetteSprite);
        }

        /// <summary>Animasi keluar dari menu, lalu menjalankan <paramref name="done"/>.</summary>
        public void PlayOutro(Action done)
        {
            if (_leaving) return;
            _leaving = true;
            StartCoroutine(OutroRoutine(done));
        }

        /// <summary>Lampu padam tersendat-sendat sampai layar hitam.</summary>
        public IEnumerator LightsOut(float duration)
        {
            _screenBusy = true;
            yield return FlickerScreen(0f, 1f, duration, ++_screenToken);
        }

        /// <summary>Lampu menyala tersendat-sendat dari layar hitam.</summary>
        public IEnumerator LightsOn(float duration)
        {
            _screenBusy = true;
            int token = ++_screenToken;
            yield return FlickerScreen(1f, 0f, duration, token);
            if (token == _screenToken) _screenBusy = false;
        }

        private IEnumerator IntroRoutine()
        {
            SetFader(1f);
            _vignetteBoost = 1f;
            if (_horrorTitle != null) _horrorTitle.Hide();
            var hiddenItem = new UIPose(_itemDrift, 0f);
            foreach (var motion in _itemMotions)
            {
                if (motion == null) continue;
                motion.Blocks = false;
                motion.Snap(hiddenItem);
            }

            // Gelap dan sunyi sejenak, lalu lampu mencoba menyala.
            yield return UITween.Wait(0.4f);
            StartCoroutine(LightsOn(_lightsOnDuration));
            StartCoroutine(Tween(1f, 0f, _lightsOnDuration + 1f, v => _vignetteBoost = v));

            float titleDelay = _lightsOnDuration * 0.5f;
            float end = _lightsOnDuration;
            if (_horrorTitle != null)
            {
                _horrorTitle.Reveal(_titleRevealDuration, titleDelay);
                end = Mathf.Max(end, titleDelay + _titleRevealDuration);
            }
            else if (_titleMotion != null)
            {
                end = Mathf.Max(end, _titleMotion.Play(this, new UIPose(Vector2.zero, 0f), UIPose.Home,
                    _titleRevealDuration, titleDelay, UITween.Linear, flicker: true));
            }

            float itemsDelay = titleDelay + _titleRevealDuration * 0.6f;
            for (int i = 0; i < _itemMotions.Length; i++)
            {
                var motion = _itemMotions[i];
                if (motion == null) continue;
                end = Mathf.Max(end, motion.Play(this, hiddenItem, UIPose.Home, _itemFlickerDuration,
                    itemsDelay + i * _itemInterval, UITween.OutCubic, flicker: true, onDone: () => motion.Blocks = true));
            }

            yield return UITween.Wait(end);
            StartCoroutine(LampFlickerRoutine());
        }

        private IEnumerator OutroRoutine(Action done)
        {
            _screenBusy = true;
            int token = ++_screenToken;
            if (_horrorTitle != null) _horrorTitle.Glitch(0.8f);
            StartCoroutine(Tween(_tension, 1f, 0.8f, v => _tension = v));
            StartCoroutine(Tween(_vignetteBoost, 1f, 0.9f, v => _vignetteBoost = v));

            var hiddenItem = new UIPose(_itemDrift, 0f);
            for (int i = 0; i < _itemMotions.Length; i++)
            {
                var motion = _itemMotions[i];
                if (motion == null) continue;
                motion.Blocks = false;
                motion.PlayTo(this, hiddenItem, 0.35f, 0.1f + i * 0.05f, UITween.InQuad, flicker: true);
            }
            if (_titleMotion != null)
                _titleMotion.PlayTo(this, new UIPose(Vector2.zero, 0f), 0.5f, 0.3f, UITween.Linear, flicker: true);

            yield return UITween.Wait(0.45f);
            yield return FlickerScreen(0f, 1f, 0.6f, token);
            yield return UITween.Wait(0.3f);
            done?.Invoke();
        }

        /// <summary>Lampu sesekali meredup beberapa kali dengan cepat, kadang disertai glitch judul.</summary>
        private IEnumerator LampFlickerRoutine()
        {
            while (!_leaving)
            {
                yield return UITween.Wait(Random.Range(_lampFlickerInterval.x, _lampFlickerInterval.y));
                if (!_lampFlicker || _screenBusy || _leaving) continue;

                if (_horrorTitle != null && Random.value < 0.5f) _horrorTitle.Glitch(0.3f);
                int flashes = Random.Range(1, 4);
                for (int i = 0; i < flashes && !_screenBusy; i++)
                {
                    SetFader(Random.Range(0.35f, 0.8f));
                    yield return UITween.Wait(Random.Range(0.04f, 0.1f));
                    if (_screenBusy) break;
                    SetFader(0f);
                    yield return UITween.Wait(Random.Range(0.05f, 0.18f));
                }
            }
        }

        /// <summary>
        /// Layar berkedip antara gelap dan terang; peluang gelap bergeser dari
        /// <paramref name="fromDark"/> ke <paramref name="toDark"/>. Berhenti bila efek layar lain dimulai.
        /// </summary>
        private IEnumerator FlickerScreen(float fromDark, float toDark, float duration, int token)
        {
            float next = 0f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (token != _screenToken) yield break;
                if (t >= next)
                {
                    float darkChance = Mathf.Lerp(fromDark, toDark, t / duration);
                    SetFader(Random.value < darkChance ? Random.Range(0.85f, 1f) : Random.Range(0f, 0.3f));
                    next = t + Random.Range(0.04f, 0.11f);
                }
                yield return null;
            }
            SetFader(toDark);
        }

        private static IEnumerator Tween(float from, float to, float duration, Action<float> set)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                set(Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            set(to);
        }

        private void UpdateBackground()
        {
            if (_backgroundMotion == null) return;
            float t = Time.unscaledTime - _startTime;
            float w = 2f * Mathf.PI / _backgroundPeriod;
            float wave = 0.5f - 0.5f * Mathf.Cos(t * w);
            var sway = new Vector2(Mathf.Sin(t * w * 0.7f), 0.5f * Mathf.Sin(t * w * 1.3f)) * _backgroundSway;
            // Sedikit diperbesar agar ayunan tidak pernah memperlihatkan tepi gambar.
            var size = _background.rect.size;
            float margin = size.x > 0f && size.y > 0f ? 2f * _backgroundSway / Mathf.Min(size.x, size.y) : 0f;
            _backgroundMotion.SetExtra(sway, 1f + margin + _backgroundZoom * wave);
        }

        private void UpdateVignette(float dt)
        {
            if (_vignette == null) return;
            float period = Mathf.Lerp(_heartbeatPeriod, _heartbeatPeriod * 0.45f, _tension);
            _beatPhase = (_beatPhase + dt / period) % 1f;
            // Dua denyut berdekatan: "dug-dug".
            float beat = Mathf.Max(Bump(_beatPhase - 0.05f), 0.6f * Bump(_beatPhase - 0.22f));
            float strength = Mathf.Lerp(_vignetteStrength, 1f, _vignetteBoost);
            var color = _vignetteColor;
            color.a = strength * (1f - _heartbeatStrength + _heartbeatStrength * beat);
            _vignette.color = color;
        }

        private static float Bump(float x) => Mathf.Exp(-(x * x) / 0.0025f);

        private void SetFader(float alpha)
        {
            var color = _fader.color;
            color.a = alpha;
            _fader.color = color;
        }

        private Image CreateVignette(Transform root)
        {
            _vignetteSprite = CreateVignetteSprite();
            var image = CreateOverlay("Vignette", root, _vignetteSprite, _vignetteColor);
            // Tepat di atas gambar latar: menggelapkan latar, tetapi tidak menutupi judul dan tombol.
            int index = _background != null && _background.parent == root ? _background.GetSiblingIndex() + 1 : 0;
            image.transform.SetSiblingIndex(index);
            return image;
        }

        private Image CreateOverlay(string objectName, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Tekstur bulat: bening di tengah, makin pekat ke tepi.</summary>
        private static Sprite CreateVignetteSprite()
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Vignette (runtime)",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.35f, d));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void AddButtonFx(Transform root)
        {
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.TryGetComponent(out MenuButtonFx _)) continue;
                var fx = button.gameObject.AddComponent<MenuButtonFx>();
                bool isMenuItem = Array.IndexOf(_items, (RectTransform)button.transform) >= 0;
                fx.Configure(_hoverScale, isMenuItem ? _menuHoverOffset : Vector2.zero, _buttonTremble);
            }
        }
    }
}
