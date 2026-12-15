using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Efek horor low-poly di tepi layar (digambar shader GhostVignette di folder Resources).
/// Saat dikejar: ranting berduri merambat dari tepi layar mengikuti detak jantung; makin dekat hantu, makin panjang dan cepat.
/// Setelah pemain pernah tertangkap: bekas cakaran dan darah di layar, pandangan sesekali menggelap (sekarat).
/// Dipasang otomatis oleh <see cref="GhostRoaming"/>; pasang manual di objek hantu untuk mengatur nilainya.
/// </summary>
[RequireComponent(typeof(GhostRoaming))]
public class GhostVignette : MonoBehaviour
{
    [Header("Saat Dikejar")]
    [Tooltip("Kepekatan saat hantu masih jauh (di Lose Range).")]
    [Range(0f, 1f)] public float farOpacity = 0.7f;
    [Tooltip("Kepekatan saat hantu hampir menangkap pemain (di Catch Range).")]
    [Range(0f, 1f)] public float nearOpacity = 1f;
    [Tooltip("Sejauh mana ranting merambat ke tengah layar saat hantu sudah dekat.")]
    [Range(0f, 1f)] public float branchLength = 0.8f;
    [Tooltip("Lama efek muncul (detik).")]
    [Min(0f)] public float fadeInDuration = 0.4f;
    [Tooltip("Lama efek menghilang (detik).")]
    [Min(0f)] public float fadeOutDuration = 1.2f;

    [Header("Detak Jantung")]
    [Tooltip("Detak per detik saat hantu masih jauh.")]
    [Min(0f)] public float farHeartRate = 1.1f;
    [Tooltip("Detak per detik saat hantu hampir menangkap pemain.")]
    [Min(0f)] public float nearHeartRate = 2f;
    [Tooltip("Volume suara detak. 0 = tanpa suara.")]
    [Range(0f, 1f)] public float heartVolume = 0.7f;
    [Tooltip("Suara satu detak. Kosongkan untuk memakai detak sintetis bawaan.")]
    public AudioClip heartClip;

    [Header("Saat Terluka")]
    [Tooltip("Kepekatan darah dan gelapnya pandangan setelah pemain pernah tertangkap.")]
    [Range(0f, 1f)] public float woundOpacity = 1f;
    [Tooltip("Jeda (detik) antara pandangan menggelap seperti hampir pingsan. 0 = tidak pernah.")]
    [Min(0f)] public float faintInterval = 9f;

    private const float DubDelay = 0.28f; // Letak "dug" kedua dalam satu siklus detak (0..1).
    private const float WoundHeartRate = 0.9f;
    private const float FaintDuration = 3f;

    private static readonly int AspectId = Shader.PropertyToID("_Aspect");
    private static readonly int FlowId = Shader.PropertyToID("_Flow");
    private static readonly int ChaseId = Shader.PropertyToID("_Chase");
    private static readonly int ReachId = Shader.PropertyToID("_Reach");
    private static readonly int BeatId = Shader.PropertyToID("_Beat");
    private static readonly int WoundId = Shader.PropertyToID("_Wound");
    private static readonly int WoundAgeId = Shader.PropertyToID("_WoundAge");
    private static readonly int WoundBeatId = Shader.PropertyToID("_WoundBeat");
    private static readonly int FaintId = Shader.PropertyToID("_Faint");

    private GhostRoaming _ghost;
    private Canvas _canvas;
    private Material _material;
    private AudioSource _heart;
    private float _chase;
    private float _heartPhase;
    private float _flow;
    private float _woundAge;

    private void Awake()
    {
        _ghost = GetComponent<GhostRoaming>();

        var shader = Resources.Load<Shader>("GhostVignette");
        if (shader == null)
        {
            Debug.LogError("Shader GhostVignette tidak ditemukan di folder Resources.", this);
            enabled = false;
            return;
        }

        _material = new Material(shader);
        if (heartClip == null) heartClip = CreateHeartbeat();
        CreateOverlay();
    }

    private void Update()
    {
        UpdateChase();
        if (_ghost.PlayerWounded) UpdateWound();

        _canvas.enabled = _chase > 0f || _ghost.PlayerWounded;
        _material.SetFloat(AspectId, (float)Screen.width / Screen.height);
    }

    private void OnDisable()
    {
        // Jangan tinggalkan efek di layar bila hantu dinonaktifkan di tengah pengejaran.
        _chase = 0f;
        if (_canvas != null) _canvas.enabled = false;
    }

    private void OnDestroy()
    {
        if (_canvas != null) Destroy(_canvas.gameObject);
        if (_material != null) Destroy(_material);
    }

    private void UpdateChase()
    {
        bool chasing = _ghost.State == GhostRoaming.GhostState.Chasing;
        float duration = chasing ? fadeInDuration : fadeOutDuration;
        _chase = Mathf.MoveTowards(_chase, chasing ? 1f : 0f, duration > 0f ? Time.deltaTime / duration : 1f);

        float proximity = _ghost.Proximity;
        if (_chase > 0f) Beat(proximity);
        else _heartPhase = -0.01f; // Sedikit di bawah 0 supaya detak pertama langsung berbunyi.

        _flow += Time.deltaTime * Mathf.Lerp(1f, 2.5f, proximity);
        _material.SetFloat(ChaseId, _chase * Mathf.Lerp(farOpacity, nearOpacity, proximity));
        _material.SetFloat(ReachId, proximity * branchLength);
        _material.SetFloat(BeatId, Pulse(_heartPhase));
        _material.SetFloat(FlowId, _flow);
    }

    private void UpdateWound()
    {
        _woundAge += Time.deltaTime;

        float faint = 0f;
        if (faintInterval > 0f)
        {
            // Menggelap di akhir tiap jeda, tetapi tidak saat dikejar supaya pemain masih bisa kabur.
            float length = Mathf.Min(FaintDuration, faintInterval);
            float t = (Mathf.Repeat(_woundAge, faintInterval) - faintInterval + length) / length;
            if (t > 0f) faint = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 2f) * (1f - _chase);
        }

        _material.SetFloat(WoundId, woundOpacity * Mathf.Clamp01(_woundAge * 4f));
        _material.SetFloat(WoundAgeId, _woundAge);
        _material.SetFloat(WoundBeatId, Pulse(_woundAge * WoundHeartRate));
        _material.SetFloat(FaintId, faint);
    }

    private void Beat(float proximity)
    {
        float previous = _heartPhase;
        _heartPhase += Time.deltaTime * Mathf.Lerp(farHeartRate, nearHeartRate, proximity);

        float volume = heartVolume * _chase * Mathf.Lerp(0.5f, 1f, proximity);
        if (Mathf.Floor(_heartPhase) > Mathf.Floor(previous))
            _heart.PlayOneShot(heartClip, volume);
        if (Mathf.Floor(_heartPhase - DubDelay) > Mathf.Floor(previous - DubDelay))
            _heart.PlayOneShot(heartClip, volume * 0.6f);
    }

    /// <summary>Denyut "dug-dug" (0..1); satu siklus tiap pertambahan <paramref name="phase"/> sebesar 1.</summary>
    private static float Pulse(float phase)
    {
        phase = Mathf.Repeat(phase, 1f);
        return Mathf.Clamp01(Thud(phase) + 0.6f * Thud(phase - DubDelay));
    }

    private static float Thud(float x)
    {
        x /= 0.06f;
        return x > 0f ? x * Mathf.Exp(1f - x) : 0f;
    }

    private void CreateOverlay()
    {
        var root = new GameObject("GhostVignetteOverlay", typeof(Canvas), typeof(AudioSource));
        _canvas = root.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = -1; // Di bawah RitualHUD (0) dan JumpscareOverlay (1000).
        _canvas.enabled = false;

        _heart = root.GetComponent<AudioSource>();
        _heart.playOnAwake = false;
        _heart.spatialBlend = 0f;

        var go = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(root.transform, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = go.GetComponent<RawImage>();
        image.material = _material;
        image.raycastTarget = false;
    }

    /// <summary>Detak sintetis (dentuman rendah yang cepat meredam) bila Heart Clip kosong.</summary>
    private static AudioClip CreateHeartbeat()
    {
        const int rate = 44100;
        const float length = 0.35f;
        var data = new float[(int)(rate * length)];
        float phase = 0f;

        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / rate;
            phase += Mathf.Lerp(90f, 40f, t / 0.15f) / rate;
            float envelope = Mathf.Clamp01(t / 0.005f) * Mathf.Exp(-14f * t) * (1f - t / length);
            data[i] = (float)System.Math.Tanh(2.5f * envelope * Mathf.Sin(2f * Mathf.PI * phase));
        }

        var clip = AudioClip.Create("Heartbeat", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
