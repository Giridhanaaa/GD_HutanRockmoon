using System.Collections;
using Hutan.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Jumpscare saat hantu menangkap pemain: kontrol pemain dimatikan, kamera menoleh ke hantu,
/// hantu menerjang ke depan wajah sambil menjerit dan layar bergetar, lalu layar menghitam.
/// Jika pemain masih punya kesempatan, pemain pingsan lalu sadar kembali; jika tidak, visual novel
/// bad ending langsung diputar (lewat Galeri Ending di Main Menu).
/// Dipanggil oleh <see cref="GhostRoaming"/>. Pasang di GameObject yang sama dengan hantu.
/// </summary>
public class GhostJumpscare : MonoBehaviour
{
    [Header("Referensi")]
    [Tooltip("Kamera pemain. Kosongkan untuk memakai Camera.main.")]
    public Camera playerCamera;
    [Tooltip("Renderer model hantu, untuk mencari posisi wajah. Kosongkan untuk mencari otomatis di anak objek.")]
    public Renderer ghostRenderer;

    [Header("Posisi Wajah")]
    [Tooltip("Jarak wajah hantu dari kamera saat jumpscare (meter).")]
    public float faceDistance = 0.3f;
    [Tooltip("Letak wajah pada model: 0 = tengah model, 1 = puncak model.")]
    [Range(-1f, 1f)] public float faceHeight = 0.85f;
    [Tooltip("Putar hantu (derajat) jika wajah model tidak menghadap kamera.")]
    public float faceYawOffset = 0f;

    [Header("Waktu (detik)")]
    public float lungeDuration = 0.15f;
    public float holdDuration = 1.4f;
    public float fadeDuration = 0.8f;

    [Header("Efek")]
    public float shakeStrength = 0.05f;
    [Tooltip("Suara jeritan. Kosongkan untuk memakai jeritan sintetis bawaan.")]
    public AudioClip screamClip;
    [Range(0f, 1f)] public float screamVolume = 1f;
    public Color flashColor = new Color(0.55f, 0f, 0f, 0.6f);

    [Header("Pingsan (masih punya kesempatan)")]
    [Tooltip("Lama layar hitam (detik) sebelum pemain sadar.")]
    [Min(0f)] public float blackoutDuration = 1.2f;
    [Tooltip("Lama pemain membuka mata (detik).")]
    [Min(0f)] public float wakeUpDuration = 2.5f;

    [Header("Bad Ending")]
    [Tooltip("Nomor ending di Galeri Ending (1 = Ending 1) yang diputar sebagai visual novel setelah jumpscare.")]
    [Min(1)] public int badEndingNumber = 1;
    [Tooltip("Scene berisi Galeri Ending yang memutar visual novel tersebut. Harus ada di Build Settings.")]
    public string endingScenePath = "Assets/Scenes/MainMenu.unity";

    public bool IsPlaying { get; private set; }

    private GameObject _overlay;
    private Image _flash;
    private Image _black;
    private AudioSource _scream;

    /// <summary>
    /// Memutar jumpscare sampai bad ending. Jika <paramref name="onSurvived"/> diisi, pemain hanya pingsan:
    /// onSurvived dipanggil saat layar hitam, lalu pemain sadar dan bisa bergerak lagi.
    /// </summary>
    public void Play(System.Action onSurvived = null)
    {
        if (IsPlaying) return;
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null)
        {
            Debug.LogError("Jumpscare membutuhkan kamera pemain.", this);
            return;
        }
        if (ghostRenderer == null) ghostRenderer = GetComponentInChildren<Renderer>();

        IsPlaying = true;
        StartCoroutine(Sequence(onSurvived));
    }

    private IEnumerator Sequence(System.Action onSurvived)
    {
        SetPlayerControl(false);

        var agent = GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;

        Transform cam = playerCamera.transform;
        float nearClip = playerCamera.nearClipPlane;
        playerCamera.nearClipPlane = Mathf.Min(playerCamera.nearClipPlane, 0.05f);

        // Hantu menerjang dari arahnya sendiri, jadi kamera menoleh ke hantu.
        Vector3 cameraPosition = cam.position;
        Vector3 direction = FacePoint() - cameraPosition;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
        {
            direction = cam.forward;
            direction.y = 0f;
        }
        if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
        direction.Normalize();

        transform.rotation = Quaternion.LookRotation(-direction) * Quaternion.Euler(0f, faceYawOffset, 0f);
        Vector3 startPosition = transform.position;
        Vector3 targetPosition = startPosition + (cameraPosition + direction * faceDistance - FacePoint());

        Quaternion cameraStart = cam.rotation;
        Vector3 cameraLocal = cam.localPosition;

        CreateOverlay();
        PlayScream();

        for (float t = 0f; t < lungeDuration; t += Time.unscaledDeltaTime)
        {
            float k = t / lungeDuration;
            transform.position = Vector3.Lerp(startPosition, targetPosition, k * k);
            cam.rotation = Quaternion.Slerp(cameraStart, LookAtFace(cam), Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        transform.position = targetPosition;

        for (float t = 0f; t < holdDuration; t += Time.unscaledDeltaTime)
        {
            float strength = Mathf.Lerp(1f, 0.4f, t / holdDuration);
            cam.localPosition = cameraLocal + Random.insideUnitSphere * shakeStrength * strength;
            cam.rotation = LookAtFace(cam);
            SetAlpha(_flash, flashColor.a * Mathf.Clamp01(1f - t / 0.35f));
            yield return null;
        }
        SetAlpha(_flash, 0f);

        for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
        {
            float k = t / fadeDuration;
            cam.localPosition = cameraLocal + Random.insideUnitSphere * shakeStrength * 0.4f * (1f - k);
            SetAlpha(_black, k);
            yield return null;
        }
        cam.localPosition = cameraLocal;
        SetAlpha(_black, 1f);

        if (onSurvived == null)
        {
            LoadBadEnding();
            yield break;
        }

        onSurvived();
        playerCamera.nearClipPlane = nearClip;
        yield return WakeUp();
    }

    private IEnumerator WakeUp()
    {
        yield return new WaitForSecondsRealtime(blackoutDuration);

        SetPlayerControl(true);
        for (float t = 0f; t < wakeUpDuration; t += Time.unscaledDeltaTime)
        {
            // Mata terbuka, terpejam sekali lagi, lalu terbuka penuh.
            float eyelid = Mathf.Cos(t / wakeUpDuration * 1.5f * Mathf.PI);
            SetAlpha(_black, eyelid * eyelid);
            yield return null;
        }

        Destroy(_overlay);
        IsPlaying = false;
    }

    private Vector3 FacePoint()
    {
        if (ghostRenderer == null) return transform.position;
        Bounds bounds = ghostRenderer.bounds;
        return bounds.center + Vector3.up * bounds.extents.y * faceHeight;
    }

    private Quaternion LookAtFace(Transform cam)
    {
        Vector3 toFace = FacePoint() - cam.position;
        return toFace.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toFace) : cam.rotation;
    }

    private void SetPlayerControl(bool active)
    {
        var controller = playerCamera.GetComponentInParent<PlayerController>();
        if (controller == null) return;
        controller.enabled = active;
        var interact = controller.GetComponent<PlayerInteract>();
        if (interact != null) interact.enabled = active;
    }

    private void PlayScream()
    {
        if (_scream == null)
        {
            _scream = playerCamera.gameObject.AddComponent<AudioSource>();
            _scream.playOnAwake = false;
            _scream.spatialBlend = 0f;
        }
        if (screamClip == null) screamClip = CreateScreech();
        _scream.PlayOneShot(screamClip, screamVolume);
    }

    private void LoadBadEnding()
    {
        int index = SceneUtility.GetBuildIndexByScenePath(endingScenePath);
        if (index < 0)
        {
            Debug.LogError($"Scene ending '{endingScenePath}' belum ada di Build Settings.", this);
            return;
        }
        EndingProgress.Request(badEndingNumber);
        SceneManager.LoadScene(index);
    }

    private void CreateOverlay()
    {
        _overlay = new GameObject("JumpscareOverlay", typeof(Canvas), typeof(CanvasScaler));
        var canvas = _overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = _overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        _flash = CreateImage(_overlay.transform, "Flash", flashColor);
        SetAlpha(_flash, flashColor.a);
        _black = CreateImage(_overlay.transform, "Fade", Color.black);
        SetAlpha(_black, 0f);
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>());
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null) return;
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    /// <summary>Jeritan sintetis (dua gelombang gergaji menurun + desis + hentakan bass) bila Scream Clip kosong.</summary>
    private static AudioClip CreateScreech()
    {
        const int rate = 44100;
        const float length = 1.6f;
        int count = (int)(rate * length);
        var data = new float[count];
        var random = new System.Random(1337);
        double phaseA = 0, phaseB = 0, phaseC = 0;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float envelope = Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-1.6f * t);
            float pitch = Mathf.Lerp(1250f, 520f, t / length) *
                          (1f + 0.04f * Mathf.Sin(2f * Mathf.PI * 13f * t));
            phaseA += pitch / rate;
            phaseB += pitch * 1.061f / rate;
            phaseC += pitch * 0.497f / rate;

            float saw = Saw(phaseA) + Saw(phaseB) + 0.6f * Saw(phaseC);
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            float thump = Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-12f * t);
            float sample = (0.28f * saw + 0.3f * noise) * envelope + 0.8f * thump;
            data[i] = (float)System.Math.Tanh(sample * 1.8f) * 0.9f;
        }

        var clip = AudioClip.Create("GhostScreech", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float Saw(double phase) => (float)(2.0 * (phase - System.Math.Floor(phase)) - 1.0);
}
