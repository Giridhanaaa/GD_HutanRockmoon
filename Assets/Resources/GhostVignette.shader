// Efek horor low-poly di tepi layar, dikendalikan oleh GhostVignette.cs.
// Semua bentuk sengaja bersudut dan berwarna datar supaya menyatu dengan gaya gamenya.
// Disimpan di folder Resources supaya ikut masuk ke hasil build.
Shader "Hutan/Ghost Vignette"
{
    Properties
    {
        // Tidak dipakai, tetapi wajib ada untuk RawImage.
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        [HideInInspector] _Aspect ("Aspect", Float) = 1.78
        [HideInInspector] _Flow ("Flow", Float) = 0
        [HideInInspector] _Chase ("Chase", Float) = 0
        [HideInInspector] _Reach ("Reach", Float) = 0
        [HideInInspector] _Beat ("Beat", Float) = 0
        [HideInInspector] _Wound ("Wound", Float) = 0
        [HideInInspector] _WoundAge ("Wound Age", Float) = 0
        [HideInInspector] _WoundBeat ("Wound Beat", Float) = 0
        [HideInInspector] _Faint ("Faint", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float _Aspect;      // lebar layar / tinggi layar
            float _Flow;        // waktu gerak ranting dan mosaik
            float _Chase;       // kepekatan efek dikejar (0..1)
            float _Reach;       // panjang ranting (0..1)
            float _Beat;        // detak jantung (0..1)
            float _Wound;       // kepekatan efek terluka (0..1)
            float _WoundAge;    // lama terluka (detik)
            float _WoundBeat;   // detak saat terluka (0..1)
            float _Faint;       // hampir pingsan (0..1)

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.x, p.y, p.x) * 0.1031f);
                q += dot(q, q.yzx + 33.33f);
                return frac((q.x + q.y) * q.z);
            }

            float Wrap(float x, float period)
            {
                return x - period * floor(x / period);
            }

            float Cross(float2 a, float2 b)
            {
                return a.x * b.y - a.y * b.x;
            }

            // Titik di lingkaran; turn 0..1 = satu putaran.
            float2 Polar(float turn, float radius)
            {
                return float2(cos(turn * 6.2831853f), sin(turn * 6.2831853f)) * radius;
            }

            // Garis patah lewat empat titik, t 0..1.
            float Bend(float4 k, float t)
            {
                t = saturate(t) * 3.0f;
                return lerp(lerp(lerp(k.x, k.y, saturate(t)), k.z, saturate(t - 1.0f)), k.w, saturate(t - 2.0f));
            }

            // Terang (0..1) permukaan yang menghadap n; cahayanya dari kiri atas.
            float Light(float2 n)
            {
                return 0.5f + 0.5f * dot(normalize(n), float2(-0.45f, 0.89f));
            }

            // Posisi dari tengah layar: tepi kiri-kanan berjarak 1, atas-bawah 0.75.
            float2 Centered(float2 uv)
            {
                return (uv * 2.0f - 1.0f) * float2(1.0f, 0.75f);
            }

            float4 Over(float4 dst, float3 color, float alpha)
            {
                return float4(color * alpha + dst.xyz * (1.0f - alpha), alpha + dst.w * (1.0f - alpha));
            }

            // Timpa dengan permukaan datar; shade = terangnya, 0 = tidak ada permukaan di titik ini.
            float4 Paint(float4 dst, float shade, float3 dark, float3 bright, float alpha)
            {
                return Over(dst, lerp(dark, bright, shade), alpha * step(0.0001f, shade));
            }

            // ---------- Mosaik segitiga ----------

            // Titik sudut mosaik di petak id; bergoyang pelan.
            float2 Corner(float2 id)
            {
                float2 rnd = float2(Hash(id + 3.1f), Hash(id + 8.7f));
                return id + (rnd - 0.5f) * 0.7f + 0.1f * sin(_Flow * 0.6f + rnd * 6.2831853f);
            }

            // Positif bila p di dalam segitiga abc.
            float Inside(float2 p, float2 a, float2 b, float2 c)
            {
                float area = Cross(b - a, c - a);
                float u = Cross(b - a, p - a) / area;
                float v = Cross(c - b, p - b) / area;
                return min(u, min(v, 1.0f - u - v));
            }

            // Segitiga tempat uv berada: x = jarak pusatnya dari tengah layar, y = angka acaknya (0..1).
            float2 Facet(float2 uv)
            {
                float2 grid = float2(_Aspect, 1.0f) * 6.0f;
                float2 p = uv * grid;
                float2 origin = floor(p - 0.5f);
                float2 center = p;
                float rnd = 0.0f;
                float best = -1.0f;
                for (int y = 0; y < 2; y++)
                {
                    for (int x = 0; x < 2; x++)
                    {
                        // Tiap petak dibelah dua segitiga (abc dan abd) menurut diagonal yang diacak.
                        float2 id = origin + float2(x, y);
                        float flip = step(0.5f, Hash(id + 12.9f));
                        float2 a = Corner(id + float2(flip, 0.0f));
                        float2 b = Corner(id + float2(1.0f - flip, 1.0f));
                        float2 c = Corner(id + float2(1.0f - flip, 0.0f));
                        float2 d = Corner(id + float2(flip, 1.0f));
                        float s = Inside(p, a, b, c);
                        if (s > best)
                        {
                            best = s;
                            center = (a + b + c) / 3.0f;
                            rnd = Hash(id + 21.3f);
                        }
                        s = Inside(p, a, b, d);
                        if (s > best)
                        {
                            best = s;
                            center = (a + b + d) / 3.0f;
                            rnd = Hash(id + 45.9f);
                        }
                    }
                }
                return float2(length(Centered(center / grid)), rnd);
            }

            // ---------- Saat dikejar ----------

            // Satu lapis ranting berduri yang merambat dari tepi layar ke tengah. Hasil: terang permukaannya.
            float Branches(float2 p, float count, float root, float tip, float width, float seed)
            {
                float turn = frac(atan2(p.y, p.x) / 6.2831853f) * count;
                float shade = 0.0f;
                for (int k = -2; k <= 2; k++)
                {
                    float id = floor(turn) + k;
                    float key = Wrap(id, count) + seed;
                    float4 rnd = float4(Hash(float2(key, 1.7f)), Hash(float2(key, 5.3f)), Hash(float2(key, 9.1f)), Hash(float2(key, 13.9f)));
                    float3 sway = sin(_Flow * float3(1.5f, 1.1f, 1.7f) + rnd.xyz * 40.0f);

                    // Sumbu ranting, dari pangkal (t = 0) ke ujung (t = 1).
                    float2 from = Polar((id + 0.5f) / count, root);
                    float2 axis = Polar((id + 0.5f + (rnd.x - 0.5f) * 1.4f) / count, lerp(min(tip, root - 0.05f), root - 0.05f, rnd.y * rnd.y) + 0.02f * sway.x) - from;
                    float len = length(axis);
                    float2 dir = axis / len;
                    float t = dot(p - from, dir) / len;

                    // Bengkok di dua ruas, makin runcing ke ujung.
                    float4 knots = float4(0.0f, rnd.z - 0.5f + 0.12f * sway.y, rnd.w - 0.5f + 0.18f * sway.z, (rnd.z - rnd.w) * 0.6f) * 0.28f * len;
                    float x = Cross(dir, p - from) - Bend(knots, t);
                    float w = width * Bend(float4(1.0f, 0.42f, 0.22f, 0.0f), t);

                    // Satu duri di tiap sisi.
                    float y = rnd.x > 0.5f ? x : -x;
                    w += width * 0.60f * saturate((t - 0.25f) / 0.22f) * step(t, 0.47f + 0.4f * y) * step(0.0f, y);
                    w += width * 0.35f * saturate((t - 0.52f) / 0.16f) * step(t, 0.68f - 0.4f * y) * step(y, 0.0f);

                    if (t < 1.0f && abs(x) < w)
                    {
                        // Dua sisi dan tiga ruas, masing-masing satu warna; pangkalnya lebih gelap.
                        float slope = t < 0.3333f ? knots.y - knots.x : t < 0.6667f ? knots.z - knots.y : knots.w - knots.z;
                        float2 along = axis / 3.0f + float2(-dir.y, dir.x) * slope;
                        float lit = 0.12f + 0.88f * Light(float2(-along.y, along.x) * (x > 0.0f ? 1.0f : -1.0f));
                        shade = max(shade, lit * (t < 0.0f ? 0.45f : t < 0.3333f ? 0.7f : t < 0.6667f ? 0.9f : 1.0f));
                    }
                }
                return shade;
            }

            float4 Chase(float4 dst, float2 uv)
            {
                float2 p = Centered(uv);
                // Jarak ujung ranting dari tengah layar; ranting tumbuh dari tepi saat efek mulai muncul.
                float tip = lerp(1.05f, lerp(0.80f, 0.48f, _Reach), saturate(_Chase * 1.4f)) - 0.04f * _Beat;
                // Bagian tengah layar pasti kosong, jadi dilewati.
                UNITY_BRANCH if (length(p) > tip - 0.05f)
                {
                    // Lapis belakang gelap, lapis depan merah; membengkak dan menyala tiap detak.
                    float swell = 1.0f + 0.2f * _Beat;
                    float glow = 0.75f + 0.6f * _Beat;
                    float back = Branches(p, 25.0f, 1.12f, tip, 0.075f * swell, 0.0f);
                    dst = Paint(dst, back, float3(0.004f, 0.0f, 0.0f), float3(0.10f, 0.001f, 0.001f) * glow, 0.95f * _Chase);
                    float front = Branches(p, 33.0f, 1.08f, tip + 0.10f, 0.060f * swell, 100.0f);
                    dst = Paint(dst, front * front, float3(0.02f, 0.0f, 0.0f), float3(0.30f, 0.006f, 0.005f) * glow, _Chase);
                }
                return dst;
            }

            // ---------- Saat terluka ----------

            // Empat bekas cakaran di sisi kiri layar. Hasil: terang permukaannya.
            float Scratches(float2 uv)
            {
                // x sepanjang cakaran, y melintang; satuannya tinggi layar.
                float2 q = float2(uv.x * _Aspect - 0.07f, uv.y - 0.74f);
                q = float2(dot(q, float2(0.40f, -0.9165f)), dot(q, float2(0.9165f, 0.40f)));

                float i = clamp(floor(q.y / 0.055f + 0.5f), 0.0f, 3.0f);
                float4 rnd = float4(Hash(float2(i, 3.0f)), Hash(float2(i, 5.3f)), Hash(float2(i, 7.1f)), Hash(float2(i, 10.9f)));
                float t = (q.x - 0.08f * rnd.y) / (0.30f + 0.18f * rnd.x - 0.05f * abs(i - 1.5f));
                float y = q.y - i * 0.055f - Bend(float4(0.0f, rnd.z - 0.5f, rnd.w - 0.5f, 0.0f) * 0.025f, t);
                float w = 0.013f * Bend(float4(0.0f, 1.0f, 0.7f, 0.0f), t);
                float side = y > 0.0f ? 0.8f : 0.2f;
                return abs(y) < w ? side : abs(y) < w * 1.5f ? 0.01f : 0.0f;
            }

            // Darah yang meleleh dari atas layar, satu tetes per kolom. Hasil: terang permukaannya.
            float Drips(float2 uv, float columns, float sheetScale, float seed)
            {
                float cell = uv.x * _Aspect * columns + seed;
                float id = floor(cell);
                float4 rnd = float4(Hash(float2(id, seed + 4.2f)), Hash(float2(id, seed + 7.7f)), Hash(float2(id, seed + 1.9f)), Hash(float2(id, seed + 3.3f)));
                float side = saturate(abs((id + 0.5f - seed) / (columns * _Aspect) * 2.0f - 1.0f));

                // Lapisan darah di tepi atas (tebal di pojok), lalu tetes yang memanjang seiring lamanya terluka.
                float sheet = 0.002f + sheetScale * side * (0.03f * rnd.w + 0.11f * side * side);
                float drop = (0.02f + 0.50f * rnd.y * rnd.y) * (0.25f + 0.75f * side) * step(rnd.x, 0.25f + 0.65f * side);
                float bottom = 1.0f - sheet - drop * (1.0f - exp(-_WoundAge * (0.1f + 0.2f * rnd.y)));

                // Siluet dari ujung ke atas: runcing, menggembung, menyempit, lalu melebar menyatu dengan lapisan.
                float w = 0.012f + 0.012f * rnd.z;
                float x = (cell - id - 0.5f) / columns;
                float y = (uv.y - bottom) / w;
                float wide = w * (y < 2.0f ? y / 2.0f : lerp(1.0f, 0.5f, saturate((y - 2.0f) / 3.0f)));
                float top = saturate((uv.y - 1.0f + sheet) / sheet);
                float center = (rnd.w - 0.5f) * 0.4f / columns;
                float edge = 0.5f / columns;
                float left = lerp(center - wide, min(center - wide, -edge), top);
                float right = lerp(center + wide, max(center + wide, edge), top);

                float shade = x < center ? 0.75f : 0.15f;
                shade += top > 0.0f ? -0.12f : y < 2.0f ? -0.05f : y < 5.0f ? 0.25f : 0.0f;
                return y > 0.0f && x > left && x < right ? shade : 0.0f;
            }

            float4 Blood(float4 dst, float2 uv)
            {
                float3 dark = float3(0.010f, 0.0f, 0.0f);
                float3 bright = float3(0.13f, 0.002f, 0.002f);
                dst = Paint(dst, Scratches(uv), dark * 0.4f, bright, 0.95f * _Wound);
                dst = Paint(dst, Drips(uv, 5.5f, 1.0f, 0.0f), dark, bright, 0.96f * _Wound);
                return Paint(dst, Drips(uv, 9.0f, 0.6f, 0.37f), dark, bright, 0.96f * _Wound);
            }

            float4 Vignette(float2 uv)
            {
                float2 facet = Facet(uv);
                float rough = facet.x + (facet.y - 0.5f) * 0.12f;

                // Terluka: pandangan menggelap dari tepi, memerah tiap detak, dan menutup saat hampir pingsan.
                float alpha = smoothstep(lerp(0.60f, -0.10f, _Faint), lerp(1.25f, 1.0f, _Faint), rough) * lerp(0.85f, 0.95f, _Faint) * _Wound;
                float4 color = Over(0.0f, float3(0.004f + 0.045f * facet.y * (facet.y + 1.2f * _WoundBeat), 0.0f, 0.0f), alpha);

                // Dikejar: bingkai gelap di belakang ranting.
                alpha = smoothstep(0.70f, 1.15f, rough + 0.03f * _Beat) * 0.9f * _Chase;
                color = Over(color, float3(0.004f + 0.045f * facet.y * (0.4f + 0.6f * _Beat), 0.0f, 0.0f), alpha);

                UNITY_BRANCH if (_Wound > 0.0f) color = Blood(color, uv);
                UNITY_BRANCH if (_Chase > 0.0f) color = Chase(color, uv);
                return color;
            }

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                return Vignette(i.uv);
            }
            ENDCG
        }
    }
}
