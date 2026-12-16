using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Hutan.UI
{
    /// <summary>
    /// Pengendali gerak satu elemen UI. Mengingat posisi & skala aslinya, lalu menggabungkan
    /// pose animasi (masuk/keluar) dengan efek tambahan (hover, getar, latar bergerak) tanpa saling
    /// menimpa. Ditambahkan otomatis lewat <see cref="Of(Component)"/>; tidak perlu dipasang manual.
    /// Animasi baru pada elemen yang sama membatalkan animasi sebelumnya.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class UIMotion : MonoBehaviour
    {
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private RectTransform _rect;
        private CanvasGroup _group;
        private Vector2 _home;
        private Vector3 _homeScale;
        private bool _ready;
        private int _token;

        private UIPose _pose = UIPose.Home;
        private Vector2 _extraOffset;
        private float _extraScale = 1f;
        private float _extraAlpha = 1f;

        public UIPose Pose => _pose;

        /// <summary>Apakah elemen menerima klik/hover. Dimatikan selama animasi agar tidak salah klik.</summary>
        public bool Blocks
        {
            get => _group.blocksRaycasts;
            set => _group.blocksRaycasts = value;
        }

        public static UIMotion Of(GameObject go) => go == null ? null : Of(go.transform);

        public static UIMotion Of(Component component)
        {
            if (component == null || !(component.transform is RectTransform)) return null;
            if (!component.TryGetComponent(out UIMotion motion))
                motion = component.gameObject.AddComponent<UIMotion>();
            motion.Init();
            return motion;
        }

        private void Init()
        {
            if (_ready) return;
            _ready = true;
            _rect = (RectTransform)transform;
            _home = _rect.anchoredPosition;
            _homeScale = _rect.localScale;
            if (!TryGetComponent(out _group)) _group = gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>Langsung pindah ke pose tertentu dan hentikan animasi yang sedang berjalan.</summary>
        public void Snap(UIPose pose)
        {
            _token++;
            SetPose(pose);
        }

        /// <summary>Efek tambahan di atas pose animasi (hover, getar, latar bergerak).</summary>
        public void SetExtra(Vector2 offset, float scale, float alpha = 1f)
        {
            _extraOffset = offset;
            _extraScale = scale;
            _extraAlpha = alpha;
            Apply();
        }

        /// <summary>
        /// Menjalankan animasi <paramref name="from"/> → <paramref name="to"/> di host. Dengan
        /// <paramref name="flicker"/>, transparansinya tersendat-sendat seperti lampu rusak, bukan memudar halus.
        /// Mengembalikan detik sampai selesai.
        /// </summary>
        public float Play(MonoBehaviour host, UIPose from, UIPose to, float duration, float delay,
                          Func<float, float> ease, bool flicker = false, Action onDone = null)
        {
            host.StartCoroutine(Run(from, to, duration, delay, ease, flicker, onDone));
            return delay + duration;
        }

        /// <summary>Seperti <see cref="Play"/>, tetapi mulai dari pose saat ini.</summary>
        public float PlayTo(MonoBehaviour host, UIPose to, float duration, float delay,
                            Func<float, float> ease, bool flicker = false, Action onDone = null)
            => Play(host, _pose, to, duration, delay, ease, flicker, onDone);

        private IEnumerator Run(UIPose from, UIPose to, float duration, float delay,
                                Func<float, float> ease, bool flicker, Action onDone)
        {
            int token = ++_token;
            SetPose(from);

            for (float d = 0f; d < delay; d += Time.unscaledDeltaTime)
            {
                yield return null;
                if (token != _token) yield break;
            }

            float flickerAlpha = from.Alpha;
            float nextFlicker = 0f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float p = t / duration;
                var pose = UIPose.Lerp(from, to, ease(p));
                if (flicker)
                {
                    if (t >= nextFlicker)
                    {
                        // Peluang "menyala" mengikuti arah animasi: makin lama makin sering (masuk) atau makin jarang (keluar).
                        float litChance = Mathf.Lerp(from.Alpha, to.Alpha, p);
                        flickerAlpha = Random.value < litChance ? Random.Range(0.7f, 1f) : Random.Range(0f, 0.15f);
                        nextFlicker = t + Random.Range(0.03f, 0.08f);
                    }
                    pose = pose.WithAlpha(flickerAlpha);
                }
                SetPose(pose);
                yield return null;
                if (token != _token) yield break;
            }

            SetPose(to);
            onDone?.Invoke();
        }

        private void SetPose(UIPose pose)
        {
            _pose = pose;
            Apply();
        }

        private void Apply()
        {
            float scale = _pose.Scale * _extraScale;
            // Skala dihitung dari tengah elemen, apa pun pivot-nya.
            Vector2 pivotToCenter = Vector2.Scale(Vector2.Scale(Center - _rect.pivot, _rect.rect.size), _homeScale);
            _rect.anchoredPosition = _home + _pose.Offset + _extraOffset + (1f - scale) * pivotToCenter;
            _rect.localScale = new Vector3(_homeScale.x * scale, _homeScale.y * scale, _homeScale.z);
            _group.alpha = _pose.Alpha * _extraAlpha;
        }
    }
}
