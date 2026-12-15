using UnityEngine;
using UnityEngine.AI;
using System.Collections;

/// <summary>
/// Hantu berkeliling di antara waypoint. Saat pemain masuk Detection Range, hantu mengejar;
/// saat pemain lolos lebih jauh dari Lose Range, hantu menyerah dan kembali ke rute.
/// Jika pemain tertangkap (Catch Range), <see cref="GhostJumpscare"/> diputar: pemain hanya terluka dan hantu menjauh,
/// sampai Chances habis dan bad ending diputar.
/// </summary>
public class GhostRoaming : MonoBehaviour
{
    public enum GhostState { Roaming, Chasing, Returning, Caught }

    [Header("Roaming Area")]
    public Transform[] waypoints;

    [Header("Movement")]
    public float moveSpeed = 2f;
    public float minWaitTime = 1f;
    public float maxWaitTime = 3f;

    [Header("Kejar Pemain")]
    [Tooltip("Transform pemain. Kosongkan untuk mencari PlayerController secara otomatis.")]
    public Transform player;
    [Tooltip("Hantu mulai mengejar saat pemain lebih dekat dari jarak ini (meter).")]
    public float detectionRange = 10f;
    [Tooltip("Hantu berhenti mengejar dan kembali ke rute saat pemain lebih jauh dari jarak ini (meter). Minimal sama dengan Detection Range.")]
    public float loseRange = 13f;
    [Tooltip("Kecepatan saat mengejar. Pemain berjalan 3.5 dan berlari 5.5, jadi nilai di antaranya membuat pemain harus berlari untuk lolos.")]
    public float chaseSpeed = 4.5f;
    [Tooltip("Pemain tertangkap saat jarak mendatar ke hantu kurang dari ini (meter).")]
    public float catchRange = 1.5f;
    [Tooltip("Lama (detik) hantu tidak bisa mendeteksi pemain lagi setelah menyerah mengejar.")]
    public float giveUpCooldown = 3f;
    [Tooltip("Pitch suara hantu (AudioSource) selama mengejar, sebagai tanda bahaya.")]
    public float chasePitch = 1.5f;

    [Header("Kesempatan Pemain")]
    [Tooltip("Tangkapan ke berapa yang memutar bad ending. Sebelum itu pemain hanya terluka.")]
    [Min(1)] public int chances = 2;
    [Tooltip("Lama (detik) hantu tidak bisa mengejar atau menangkap pemain lagi, dihitung sejak pemain pingsan.")]
    public float gracePeriod = 10f;

    [Header("Jumpscare")]
    [Tooltip("Kosongkan untuk memakai GhostJumpscare di objek yang sama.")]
    public GhostJumpscare jumpscare;

    private const float RepathInterval = 0.2f;

    public GhostState State { get; private set; } = GhostState.Roaming;

    /// <summary>Kedekatan hantu dengan pemain: 0 di Lose Range (atau lebih jauh), 1 di Catch Range.</summary>
    public float Proximity => Mathf.InverseLerp(loseRange, catchRange, DistanceToPlayer());

    /// <summary>Pemain sudah pernah tertangkap.</summary>
    public bool PlayerWounded => timesCaught > 0;

    private NavMeshAgent agent;
    private AudioSource voice;
    private float roamPitch = 1f;
    private int previousWaypoint = -1;
    private Coroutine waitRoutine;
    private float nextDetectTime;
    private float nextRepathTime;
    private int timesCaught;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        if (agent == null)
        {
            Debug.LogError("Ghost membutuhkan NavMeshAgent!", this);
            enabled = false;
            return;
        }

        agent.speed = moveSpeed;
        agent.stoppingDistance = 0.3f;

        voice = GetComponent<AudioSource>();
        if (voice != null) roamPitch = voice.pitch;

        if (jumpscare == null) jumpscare = GetComponent<GhostJumpscare>();

        if (GetComponent<GhostVignette>() == null) gameObject.AddComponent<GhostVignette>();

        if (player == null)
        {
            var playerController = FindAnyObjectByType<PlayerController>();
            if (playerController != null) player = playerController.transform;
            else Debug.LogWarning("Hantu tidak menemukan pemain; fitur mengejar tidak aktif.", this);
        }
    }

    void Start()
    {
        if (waypoints == null || waypoints.Length == 0)
        {
            Debug.LogWarning("Tambahkan waypoint untuk Ghost!", this);
            return;
        }

        ChooseNextWaypoint();
    }

    void Update()
    {
        if (State == GhostState.Caught || !agent.isOnNavMesh)
            return;

        // Pemain sedang pingsan atau baru membuka mata.
        if (jumpscare != null && jumpscare.IsPlaying)
            return;

        float distance = DistanceToPlayer();

        if (distance <= catchRange && Time.time >= nextDetectTime)
        {
            CatchPlayer();
            return;
        }

        if (State == GhostState.Chasing)
        {
            if (distance > loseRange)
            {
                GiveUp();
            }
            else if (Time.time >= nextRepathTime)
            {
                nextRepathTime = Time.time + RepathInterval;
                agent.SetDestination(player.position);
            }
            return;
        }

        if (distance <= detectionRange && Time.time >= nextDetectTime)
        {
            StartChase();
            return;
        }

        Patrol();
    }

    void Patrol()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;

        if (waitRoutine != null || agent.pathPending)
            return;

        if (agent.hasPath && agent.remainingDistance <=
            agent.stoppingDistance + 0.1f)
        {
            // Sampai di waypoint: hantu yang baru menyerah kembali berkeliling biasa.
            State = GhostState.Roaming;
            waitRoutine = StartCoroutine(WaitAndMove());
        }
        else if (!agent.hasPath)
        {
            ChooseNextWaypoint();
        }
    }

    IEnumerator WaitAndMove()
    {
        agent.isStopped = true;

        yield return new WaitForSeconds(
            Random.Range(minWaitTime, maxWaitTime)
        );

        agent.isStopped = false;
        waitRoutine = null;

        ChooseNextWaypoint();
    }

    void StopWaiting()
    {
        if (waitRoutine != null)
        {
            StopCoroutine(waitRoutine);
            waitRoutine = null;
        }
        agent.isStopped = false;
    }

    void StartChase()
    {
        StopWaiting();
        State = GhostState.Chasing;
        agent.speed = chaseSpeed;
        agent.autoBraking = false;
        nextRepathTime = Time.time + RepathInterval;
        agent.SetDestination(player.position);
        if (voice != null) voice.pitch = chasePitch;
    }

    void GiveUp()
    {
        State = GhostState.Returning;
        nextDetectTime = Time.time + giveUpCooldown;
        agent.speed = moveSpeed;
        agent.autoBraking = true;
        if (voice != null) voice.pitch = roamPitch;

        int nearest = NearestWaypoint();
        if (nearest >= 0)
        {
            previousWaypoint = nearest;
            agent.SetDestination(waypoints[nearest].position);
        }
        else
        {
            agent.ResetPath();
        }
    }

    void CatchPlayer()
    {
        State = GhostState.Caught;
        StopWaiting();
        agent.ResetPath();
        agent.isStopped = true;

        timesCaught++;
        if (jumpscare == null) Debug.LogWarning("Pemain tertangkap, tetapi GhostJumpscare belum dipasang di hantu.", this);
        else if (timesCaught < chances) jumpscare.Play(LetPlayerGo);
        else jumpscare.Play();
    }

    /// <summary>Pemain selamat (layar sedang hitam): hantu pindah ke waypoint terjauh dan kembali berkeliling.</summary>
    void LetPlayerGo()
    {
        Vector3 position = FarthestWaypoint();
        if (NavMesh.SamplePosition(position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            position = hit.position;

        // Agent dimatikan oleh jumpscare; dinyalakan lagi setelah hantu berada di NavMesh.
        transform.position = position;
        agent.enabled = true;
        agent.isStopped = false;

        GiveUp();
        nextDetectTime = Time.time + gracePeriod;
    }

    float DistanceToPlayer()
    {
        if (player == null)
            return float.PositiveInfinity;

        Vector3 offset = player.position - transform.position;
        offset.y = 0f;
        return offset.magnitude;
    }

    int NearestWaypoint()
    {
        int nearest = -1;
        float best = float.PositiveInfinity;
        if (waypoints == null) return nearest;

        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null) continue;
            float distance = (waypoints[i].position - transform.position).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                nearest = i;
            }
        }
        return nearest;
    }

    /// <summary>Posisi waypoint yang paling jauh dari pemain, atau posisi hantu sekarang jika tidak ada waypoint.</summary>
    Vector3 FarthestWaypoint()
    {
        Vector3 farthest = transform.position;
        float best = -1f;
        if (waypoints == null) return farthest;

        foreach (Transform waypoint in waypoints)
        {
            if (waypoint == null) continue;
            float distance = (waypoint.position - player.position).sqrMagnitude;
            if (distance > best)
            {
                best = distance;
                farthest = waypoint.position;
            }
        }
        return farthest;
    }

    void ChooseNextWaypoint()
    {
        if (!agent.isOnNavMesh)
            return;

        if (waypoints == null || waypoints.Length == 0)
            return;

        if (waypoints.Length == 1)
        {
            agent.SetDestination(waypoints[0].position);
            previousWaypoint = 0;
            return;
        }

        int nextWaypoint;

        do
        {
            nextWaypoint = Random.Range(0, waypoints.Length);
        }
        while (nextWaypoint == previousWaypoint);

        previousWaypoint = nextWaypoint;

        agent.SetDestination(waypoints[nextWaypoint].position);
    }

    void OnValidate()
    {
        detectionRange = Mathf.Max(0f, detectionRange);
        loseRange = Mathf.Max(loseRange, detectionRange);
        catchRange = Mathf.Max(0.1f, catchRange);
        giveUpCooldown = Mathf.Max(0f, giveUpCooldown);
        gracePeriod = Mathf.Max(0f, gracePeriod);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        Gizmos.color = new Color(1f, 0.85f, 0f);
        Gizmos.DrawWireSphere(position, detectionRange);
        Gizmos.color = new Color(0.6f, 0.6f, 0.6f);
        Gizmos.DrawWireSphere(position, loseRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(position, catchRange);
    }
}
