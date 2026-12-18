using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public class RomanOfficerAI : MonoBehaviour
{
    public enum OfficerState
    {
        Waiting,
        Approaching,
        Scanning,
        Alerted,
        Departing
    }

    [Header("References")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private PlayerController player;
    [SerializeField] private Transform startPoint;
    [SerializeField] private Transform scanPoint;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip hornWarningClip;
    [SerializeField] private Animator animator;

    [Header("Cycle & Speeds")]
    [SerializeField] private float cycleInterval = 45f;
    [SerializeField] private float scanDuration = 6f;
    [SerializeField] private float patrolSpeed = 3.5f;
    [SerializeField] private float alertSpeed = 5.5f;
    [SerializeField] private float timeToForgetPlayer = 3f;

    [Header("Sensory Thresholds (RunicStrikeDesign)")]
    [SerializeField] private float hornCueDistance = 40f;
    [SerializeField] private float lampWarningDistance = 35f;
    [SerializeField] private float audioDetectionRadius = 30f;
    [SerializeField] private float visualDetectionRadius = 25f;
    [SerializeField] private float combatCatchDistance = 2.2f;
    [SerializeField] private float overStrikeSuspicionGain = 40f;
    [SerializeField] private float normalStrikeSuspicionGain = 15f;

    [Header("Events")]
    public UnityEvent onHornWarning;
    public UnityEvent<bool> onLampWarningChanged;
    public UnityEvent<float> onSuspicionChanged;
    public UnityEvent onPatrolCombatTriggered;

    private OfficerState state = OfficerState.Waiting;
    private float stateTimer;
    private float lostPlayerTimer;
    private float suspicion;
    private bool hornPlayedThisCycle;
    private bool lampWarningActive;

    //runs before start(), make sure every parameter in it's place
    private void Awake()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
    }

    private void Start()
    {
        if (agent == null) { enabled = false; return; }
        EnterWaiting(initialDelay: 5f); // First patrol comes in short time, then the delay above
    }

    //Debug line to know were the officer stopped in the route if he stopped.
    private bool TryGetNavMeshPoint(Vector3 rawPos, out Vector3 navPos)
    {
        if (NavMesh.SamplePosition(rawPos, out NavMeshHit hit, 10f, NavMesh.AllAreas))
        {
            navPos = hit.position;
            return true;
        }

        Debug.LogWarning($"[RomanOfficerAI] Position {rawPos} is off the NavMesh!", this);
        navPos = rawPos;
        return false;
    }

    private void Update()
    {
        //choose between 5 types of update
        switch (state)
        {
            case OfficerState.Waiting:
                UpdateWaiting();
                break;
            case OfficerState.Approaching:
                UpdateApproaching();
                break;
            case OfficerState.Scanning:
                UpdateScanning();
                break;
            case OfficerState.Alerted:
                UpdateAlerted();
                break;
            case OfficerState.Departing:
                UpdateDeparting();
                break;
        }
        animator.SetFloat("Speed", agent.velocity.magnitude);
        animator.SetBool("IsScanning", state == OfficerState.Scanning);
    }

    private void EnterWaiting(float initialDelay = -1f)
    {
        state = OfficerState.Waiting;
        stateTimer = initialDelay >= 0f ? initialDelay : cycleInterval;// handels first (short) delay
        SetLampWarning(false);
        SetSuspicion(0f);
        agent.isStopped = true;
    }

    private void UpdateWaiting()
    {
        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            if (startPoint != null && TryGetNavMeshPoint(startPoint.position, out Vector3 startNav))
                agent.Warp(startNav);

            hornPlayedThisCycle = false;
            state = OfficerState.Approaching;
            agent.isStopped = false;
            agent.speed = patrolSpeed;

            if (scanPoint != null && TryGetNavMeshPoint(scanPoint.position, out Vector3 scanNav))
                agent.SetDestination(scanNav);
        }
    }

    private void UpdateApproaching()
    {
        float distToStele = scanPoint != null
            ? Vector3.Distance(transform.position, scanPoint.position)
            : float.MaxValue;

        if (!hornPlayedThisCycle && distToStele <= hornCueDistance)
        {
            hornPlayedThisCycle = true;
            if (audioSource != null && hornWarningClip != null)
                audioSource.PlayOneShot(hornWarningClip);
            onHornWarning?.Invoke();
        }

        UpdateLampWarning(distToStele);

        if (CanSeePlayer())
        {
            EnterAlerted();
            return;
        }

        if (HasReachedDestination())
        {
            state = OfficerState.Scanning;
            stateTimer = scanDuration;
            agent.isStopped = true;
        }
    }

    private void UpdateScanning()
    {
        float distToStele = scanPoint != null
            ? Vector3.Distance(transform.position, scanPoint.position)
            : float.MaxValue;

        UpdateLampWarning(distToStele);

        if (CanSeePlayer())
        {
            EnterAlerted();
            return;
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
            EnterDeparting();
    }

    private void EnterAlerted()
    {
        state = OfficerState.Alerted;
        lostPlayerTimer = 0f;
        SetSuspicion(100f);
        SetLampWarning(false);
        agent.isStopped = false;
        agent.speed = alertSpeed;
    }

    private void UpdateAlerted()
    {
        if (player == null) { EnterDeparting(); return; }

        float distToPlayer = Vector3.Distance(transform.position, player.transform.position);
        if (distToPlayer <= combatCatchDistance)
        {
            onPatrolCombatTriggered?.Invoke(); // Hook to GameManager (-15s Daylight, -2 Strikes)
            EnterDeparting();
            return;
        }

        if (CanSeePlayer())
        {
            lostPlayerTimer = 0f;
            agent.SetDestination(player.transform.position);
        }
        else
        {
            lostPlayerTimer += Time.deltaTime;
            if (lostPlayerTimer >= timeToForgetPlayer)
                EnterDeparting();
        }
    }

    private void EnterDeparting()
    {
        state = OfficerState.Departing;
        SetLampWarning(false);
        agent.isStopped = false;
        agent.speed = patrolSpeed;
        if (exitPoint != null && TryGetNavMeshPoint(exitPoint.position, out Vector3 exitNav))
            agent.SetDestination(exitNav);
    }

    private void UpdateDeparting()
    {
        if (HasReachedDestination())
            EnterWaiting();
    }

    // Call this from SteleController when a hammer strike happens
    public void NotifyHammerStrike(bool isOverStrike)
    {
        if (state == OfficerState.Waiting || state == OfficerState.Departing || player == null)
            return;

        float dist = Vector3.Distance(transform.position, player.transform.position);
        if (dist >= audioDetectionRadius) return;

        float gain = isOverStrike ? overStrikeSuspicionGain : normalStrikeSuspicionGain;
        SetSuspicion(suspicion + gain);

        if (suspicion >= 100f)
            EnterAlerted();
    }

    private bool CanSeePlayer()
    {
        if (player == null) return false;

        float distance = Vector3.Distance(transform.position, player.transform.position);
        float effectiveRange = player.TorchOn ? visualDetectionRadius : visualDetectionRadius * 0.5f;
        bool exposed = !player.IsHiding || player.TorchOn;

        if (distance >= effectiveRange || !exposed)
            return false;

        return true;
    }

    private void UpdateLampWarning(float distToStele)
    {
        bool shouldWarn = player != null && player.TorchOn && distToStele <= lampWarningDistance;
        SetLampWarning(shouldWarn);
    }

    private void SetLampWarning(bool active)
    {
        if (lampWarningActive == active) return;
        lampWarningActive = active;
        onLampWarningChanged?.Invoke(active);
    }

    private void SetSuspicion(float value)
    {
        suspicion = Mathf.Clamp(value, 0f, 100f);
        onSuspicionChanged?.Invoke(suspicion);
    }

    private bool HasReachedDestination()
    {
        return !agent.pathPending && agent.hasPath && agent.remainingDistance <= agent.stoppingDistance;
    }
}