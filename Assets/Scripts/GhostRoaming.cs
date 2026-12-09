using UnityEngine;
using UnityEngine.AI;
using System.Collections;

/// <summary>
/// Hantu berkeliling di antara waypoint. Saat pemain masuk Detection Range, hantu mengejar;
/// saat pemain lolos lebih jauh dari Lose Range, hantu menyerah dan kembali ke rute.
/// Jika pemain tertangkap (Catch Range), <see cref="GhostJumpscare"/> diputar.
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

    [Header("Jumpscare")]
    [Tooltip("Kosongkan untuk memakai GhostJumpscare di objek yang sama.")]
    public GhostJumpscare jumpscare;

    private const float RepathInterval = 0.2f;

    public GhostState State { get; private set; } = GhostState.Roaming;

    private NavMeshAgent agent;
    private AudioSource voice;
    private float roamPitch = 1f;
    private int previousWaypoint = -1;
    private Coroutine waitRoutine;
    private float nextDetectTime;
    private float nextRepathTime;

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

        float distance = DistanceToPlayer();

        if (distance <= catchRange)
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

        if (jumpscare != null) jumpscare.Play();
        else Debug.LogWarning("Pemain tertangkap, tetapi GhostJumpscare belum dipasang di hantu.", this);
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
