using UnityEngine;

namespace Hutan.UI
{
    /// <summary>Keadaan visual elemen UI relatif terhadap posisi aslinya: geser, transparansi, skala.</summary>
    public readonly struct UIPose
    {
        public readonly Vector2 Offset;
        public readonly float Alpha;
        public readonly float Scale;

        public UIPose(Vector2 offset, float alpha = 1f, float scale = 1f)
        {
            Offset = offset;
            Alpha = alpha;
            Scale = scale;
        }

        /// <summary>Posisi asli, terlihat penuh, ukuran normal.</summary>
        public static UIPose Home => new UIPose(Vector2.zero);

        public UIPose WithAlpha(float alpha) => new UIPose(Offset, alpha, Scale);

        public static UIPose Lerp(UIPose from, UIPose to, float k) => new UIPose(
            Vector2.LerpUnclamped(from.Offset, to.Offset, k),
            Mathf.Lerp(from.Alpha, to.Alpha, k),
            Mathf.LerpUnclamped(from.Scale, to.Scale, k));
    }

    /// <summary>Kurva easing dan penunggu waktu untuk animasi UI (memakai waktu unscaled).</summary>
    public static class UITween
    {
        public static float Linear(float t) => t;

        /// <summary>Cepat di awal, melambat di akhir — untuk elemen yang masuk.</summary>
        public static float OutCubic(float t)
        {
            t = 1f - t;
            return 1f - t * t * t;
        }

        /// <summary>Pelan di awal, makin cepat — untuk elemen yang keluar.</summary>
        public static float InQuad(float t) => t * t;

        /// <summary>Sedikit melewati tujuan lalu kembali — kesan "memantul".</summary>
        public static float OutBack(float t)
        {
            const float s = 1.70158f;
            t -= 1f;
            return 1f + (s + 1f) * t * t * t + s * t * t;
        }

        public static WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds);
    }
}
