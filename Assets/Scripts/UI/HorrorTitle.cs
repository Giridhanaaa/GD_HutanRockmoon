using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Hutan.UI
{
    /// <summary>
    /// Efek teks horor untuk TextMeshPro: tiap huruf bergetar pelan, huruf bisa dimunculkan satu per
    /// satu dalam urutan acak sambil berkedip (<see cref="Reveal"/>), dan sesekali terjadi glitch:
    /// huruf melompat ke samping, berubah merah, atau meredup sesaat (<see cref="Glitch"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HorrorTitle : MonoBehaviour
    {
        private const float RevealFlicker = 0.3f;
        private const float RevealStep = 0.05f;

        [Tooltip("Getaran tiap huruf (piksel). 0 = diam.")]
        [SerializeField, Min(0f)] private float _tremble = 1.6f;
        [SerializeField, Min(0f)] private float _trembleSpeed = 7f;
        [Tooltip("Glitch otomatis sesekali.")]
        [SerializeField] private bool _autoGlitch = true;
        [Tooltip("Jeda acak (detik) antar glitch otomatis.")]
        [SerializeField] private Vector2 _glitchInterval = new Vector2(4f, 9f);
        [SerializeField] private Color _glitchColor = new Color(0.85f, 0.05f, 0.05f, 1f);

        private TMP_Text _text;
        private bool _hidden;
        private float[] _revealAt;
        private float _revealStart;
        private float _revealEnd;
        private int _seed;
        private float _glitchUntil;
        private float _nextGlitchFrame;
        private float _nextAutoGlitch;
        private Vector2[] _glitchOffset = new Vector2[0];
        private float[] _glitchAlpha = new float[0];
        private bool[] _glitchRed = new bool[0];

        private TMP_Text Text => _text != null ? _text : _text = GetComponent<TMP_Text>();

        public void Configure(float tremble, bool autoGlitch, Vector2 glitchInterval)
        {
            _tremble = tremble;
            _autoGlitch = autoGlitch;
            _glitchInterval = glitchInterval;
        }

        private void OnEnable() => ScheduleAutoGlitch(0f);

        /// <summary>Sembunyikan semua huruf sampai <see cref="Reveal"/> dipanggil.</summary>
        public void Hide()
        {
            _hidden = true;
            _revealAt = null;
        }

        /// <summary>
        /// Munculkan huruf dalam urutan acak, masing-masing berkedip dulu sebelum menyala.
        /// Selama <paramref name="delay"/> semua huruf tetap tersembunyi.
        /// </summary>
        public void Reveal(float duration, float delay = 0f)
        {
            if (Text == null) return;
            Text.ForceMeshUpdate();
            int count = Text.textInfo.characterCount;
            float span = Mathf.Max(0f, duration - RevealFlicker);
            _revealAt = new float[count];
            for (int i = 0; i < count; i++) _revealAt[i] = Random.Range(0f, span);
            _revealStart = Time.unscaledTime + delay;
            _revealEnd = _revealStart + duration;
            _seed = Random.Range(1, int.MaxValue);
            _hidden = false;
            ScheduleAutoGlitch(delay + duration);
        }

        /// <summary>Glitch sesaat: huruf melompat, sebagian merah, sebagian meredup.</summary>
        public void Glitch(float duration)
        {
            _glitchUntil = Time.unscaledTime + duration;
            _nextGlitchFrame = 0f;
        }

        private void ScheduleAutoGlitch(float extraDelay)
        {
            _nextAutoGlitch = Time.unscaledTime + extraDelay + Random.Range(_glitchInterval.x, _glitchInterval.y);
        }

        private void LateUpdate()
        {
            var text = Text;
            if (text == null) return;
            float now = Time.unscaledTime;

            if (_revealAt != null && now >= _revealEnd) _revealAt = null;
            if (_autoGlitch && !_hidden && _revealAt == null && now >= _nextAutoGlitch)
            {
                Glitch(Random.Range(0.2f, 0.45f));
                ScheduleAutoGlitch(0f);
            }

            text.ForceMeshUpdate();
            var info = text.textInfo;
            int count = info.characterCount;
            bool glitching = now < _glitchUntil;
            if (glitching && now >= _nextGlitchFrame) RollGlitchFrame(count, now);

            Color32 red = _glitchColor;
            for (int i = 0; i < count; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;

                float n = now * _trembleSpeed;
                var offset = new Vector3(
                    (Mathf.PerlinNoise(n, i * 3.17f) - 0.5f) * 2f * _tremble,
                    (Mathf.PerlinNoise(i * 5.31f, n) - 0.5f) * 2f * _tremble, 0f);
                float alpha = CharAlpha(i, now);
                bool isRed = false;
                if (glitching && i < _glitchOffset.Length)
                {
                    offset += (Vector3)_glitchOffset[i];
                    alpha *= _glitchAlpha[i];
                    isRed = _glitchRed[i];
                }

                var mesh = info.meshInfo[ch.materialReferenceIndex];
                for (int v = ch.vertexIndex; v < ch.vertexIndex + 4; v++)
                {
                    mesh.vertices[v] += offset;
                    var c = isRed ? new Color32(red.r, red.g, red.b, mesh.colors32[v].a) : mesh.colors32[v];
                    c.a = (byte)(c.a * alpha);
                    mesh.colors32[v] = c;
                }
            }

            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        private float CharAlpha(int index, float now)
        {
            if (_hidden) return 0f;
            if (_revealAt == null || index >= _revealAt.Length) return 1f;

            float local = now - _revealStart - _revealAt[index];
            if (local < 0f) return 0f;
            if (local >= RevealFlicker) return 1f;

            // Kedip berganti tiap RevealStep detik; makin lama makin sering menyala.
            int step = Mathf.FloorToInt(local / RevealStep);
            float litChance = 0.25f + 0.75f * (local / RevealFlicker);
            return Hash(index, step) < litChance ? 1f : 0.1f;
        }

        private void RollGlitchFrame(int count, float now)
        {
            if (_glitchOffset.Length < count)
            {
                _glitchOffset = new Vector2[count];
                _glitchAlpha = new float[count];
                _glitchRed = new bool[count];
            }

            // Besar lompatan menyesuaikan ukuran huruf agar judul kecil tidak berantakan.
            float unit = Text.fontSize / 100f;
            float shift = Random.Range(-4f, 4f) * unit;
            for (int i = 0; i < count; i++)
            {
                bool hit = Random.value < 0.45f;
                _glitchOffset[i] = new Vector2(
                    shift + (hit ? Random.Range(-14f, 14f) * unit : 0f),
                    hit ? Random.Range(-4f, 4f) * unit : 0f);
                _glitchRed[i] = hit && Random.value < 0.6f;
                _glitchAlpha[i] = hit && Random.value < 0.3f ? Random.Range(0.1f, 0.5f) : 1f;
            }
            _nextGlitchFrame = now + Random.Range(0.04f, 0.08f);
        }

        private float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)_seed;
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
