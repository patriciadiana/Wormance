using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class HenNPC : MonoBehaviour, IInteractable
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2.2f;
    [SerializeField] private float perchDistance = 1.3f;
    [SerializeField] private float chaseDistance = 3.5f;
    [SerializeField] private float repathInterval = 0.5f;

    [Header("Pecking")]
    [SerializeField] private float peckInterval = 1.5f;
    [SerializeField] private int peckHappinessLoss = 2;

    [Header("Fleeing")]
    [SerializeField] private Transform fleePoint;
    [SerializeField] private float fleeArrivalDistance = 1f;
    [SerializeField] private float fleeTimeout = 10f;

    [Header("Interaction")]
    [SerializeField] private string interactPrompt = "Shoo hen";

    private NavMeshAgent agent;
    private WormAI worm;
    private bool reachedWorm;
    private bool isFleeing;
    private float nextRepathTime;
    private float nextPeckTime;
    private float fleeStartedAt;

    public void Setup(WormAI wormAI, Transform fleeDestination)
    {
        worm = wormAI;
        fleePoint = fleeDestination;
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (agent != null) agent.speed = moveSpeed;
    }

    private void Start()
    {
        TrySetDestination();
    }

    private void Update()
    {
        if (isFleeing)
        {
            UpdateFleeing();
            return;
        }

        if (worm == null || worm.Stats == null) return;

        float dist = Vector3.Distance(transform.position, worm.transform.position);

        if (!reachedWorm && dist <= perchDistance)
        {
            reachedWorm = true;
            if (agent != null && agent.isOnNavMesh) agent.ResetPath();
            nextPeckTime = Time.time;
        }
        else if (reachedWorm && dist > chaseDistance)
        {
            reachedWorm = false;
        }

        if (reachedWorm)
        {
            if (Time.time >= nextPeckTime)
            {
                nextPeckTime = Time.time + peckInterval;
                worm.Stats.Modify(StatsType.Happiness, -peckHappinessLoss);
            }
        }
        else if (Time.time >= nextRepathTime)
        {
            nextRepathTime = Time.time + repathInterval;
            TrySetDestination();
        }
    }

    private void UpdateFleeing()
    {
        bool arrived = agent != null && agent.isOnNavMesh &&
            !agent.pathPending && agent.hasPath &&
            agent.remainingDistance <= Mathf.Max(fleeArrivalDistance, agent.stoppingDistance);

        if (arrived || Time.time - fleeStartedAt >= fleeTimeout)
        {
            Destroy(gameObject);
        }
    }

    private void TrySetDestination()
    {
        if (agent == null || !agent.isOnNavMesh || worm == null) return;
        agent.isStopped = false;
        agent.SetDestination(worm.transform.position);
    }

    public string GetPrompt() => isFleeing ? null : interactPrompt;

    public void Interact(GameObject interactor)
    {
        if (isFleeing) return;

        if (fleePoint == null || agent == null || !agent.isOnNavMesh)
        {
            Destroy(gameObject);
            return;
        }

        isFleeing = true;
        reachedWorm = false;
        fleeStartedAt = Time.time;

        agent.isStopped = false;
        if (!agent.SetDestination(fleePoint.position))
        {
            Destroy(gameObject);
        }
    }
}