using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Hutan.UI
{
    /// <summary>
    /// Efek tombol bernuansa horor: saat kursor masuk tombol berkedip sebentar seperti lampu rusak,
    /// selama kursor di atasnya tombol gemetar pelan (dan opsional bergeser), saat ditekan mengecil,
    /// dan saat diklik terguncang. Tombol yang tidak bisa diklik (mis. slot terkunci) tidak bereaksi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuButtonFx : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        private const float JitterInterval = 0.04f;
        private const float EnterFlickerTime = 0.2f;
        private const float ShakeTime = 0.3f;

        [SerializeField] private float _hoverScale = 1.04f;
        [SerializeField] private float _pressScale = 0.95f;
        [Tooltip("Geseran saat kursor di atas tombol, mis. (14, 0) = sedikit ke kanan.")]
        [SerializeField] private Vector2 _hoverOffset;
        [Tooltip("Getaran (piksel) selama kursor di atas tombol. 0 = diam.")]
        [SerializeField, Min(0f)] private float _tremble = 1.5f;
        [Tooltip("Kekuatan guncangan (piksel) saat tombol diklik.")]
        [SerializeField, Min(0f)] private float _clickShake = 8f;
        [SerializeField, Min(1f)] private float _speed = 16f;

        private Selectable _selectable;
        private UIMotion _motion;
        private bool _hovered;
        private bool _pressed;
        private float _hover;
        private float _press;
        private float _shake;
        private float _flickerTime;
        private float _jitterTimer;
        private Vector2 _jitter;
        private Vector2 _shakeDir;
        private float _flickerAlpha = 1f;

        private bool Live => _selectable == null || _selectable.IsInteractable();

        public void Configure(float hoverScale, Vector2 hoverOffset, float tremble)
        {
            _hoverScale = hoverScale;
            _hoverOffset = hoverOffset;
            _tremble = tremble;
        }

        private void Awake()
        {
            TryGetComponent(out _selectable);
            _motion = UIMotion.Of(this);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (Live) _flickerTime = EnterFlickerTime;
        }

        public void OnPointerExit(PointerEventData eventData) => _hovered = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) _pressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) _pressed = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Live) _shake = _clickShake;
        }

        private void Update()
        {
            bool live = Live;
            float hoverTarget = live && _hovered ? 1f : 0f;
            float pressTarget = live && _pressed ? 1f : 0f;
            bool settled = _hover == hoverTarget && _press == pressTarget;
            if (settled && _hover == 0f && _shake <= 0f && _flickerTime <= 0f) return;

            float dt = Time.unscaledDeltaTime;
            float step = 1f - Mathf.Exp(-_speed * dt);
            _hover = Settle(_hover, hoverTarget, step);
            _press = Settle(_press, pressTarget, step);
            _shake = Mathf.MoveTowards(_shake, 0f, _clickShake * dt / ShakeTime);
            _flickerTime -= dt;

            // Getaran berganti arah beberapa kali per detik (bukan tiap frame) agar terasa gemetar, bukan kabur.
            _jitterTimer -= dt;
            if (_jitterTimer <= 0f)
            {
                _jitterTimer = JitterInterval;
                _jitter = Random.insideUnitCircle * _tremble;
                _shakeDir = Random.insideUnitCircle.normalized;
                _flickerAlpha = Random.value < 0.5f ? Random.Range(0.25f, 0.6f) : 1f;
            }

            Vector2 offset = (_hoverOffset + _jitter) * _hover + _shakeDir * _shake;
            float scale = Mathf.LerpUnclamped(1f, _hoverScale, _hover) * Mathf.LerpUnclamped(1f, _pressScale, _press);
            float alpha = _flickerTime > 0f ? _flickerAlpha : 1f;
            _motion.SetExtra(offset, scale, alpha);
        }

        private void OnDisable()
        {
            _hovered = _pressed = false;
            _hover = _press = _shake = _flickerTime = 0f;
            if (_motion != null) _motion.SetExtra(Vector2.zero, 1f);
        }

        private static float Settle(float value, float target, float step)
        {
            value = Mathf.Lerp(value, target, step);
            return Mathf.Abs(value - target) < 0.001f ? target : value;
        }
    }
}
