
using UnityEngine;

public class NeighbourSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject neighbourPrefab;
    [SerializeField] private Transform neighbourHousePoint;
    [SerializeField] private Transform playerDoorPoint;
    [SerializeField] private Transform snoopPoint;

    [Header("First Meeting")]
    [SerializeField] private DialogueData firstMeetingDialogue;
    [SerializeField] private GameObject firstMeetingPresentPrefab;

    [Header("Visits - High Suspicion")]
    [SerializeField] private DialogueData[] highSuspicionDialogues;
    [SerializeField] private GameObject[] highSuspicionPresents;

    [Header("Visits - Low Suspicion")]
    [SerializeField] private DialogueData[] lowSuspicionDialogues;
    [SerializeField] private GameObject[] lowSuspicionPresents;

    [Header("Endings")]
    [SerializeField] private int finalDay = 10;
    [SerializeField] private DialogueData endingBestFriendsDialogue;
    [SerializeField] private DialogueData endingArrestDialogue;
    [SerializeField] private float endingSuspicionThreshold = 60f;

    [Header("Settings")]
    [SerializeField] private int minFirstDay = 2;
    [SerializeField] private int maxFirstDay = 4;
    [SerializeField] private float highSuspicionThreshold = 50f;
    [SerializeField, Range(0f, 1f)] private float highSuspicionSpawnChance = 0.8f;
    [SerializeField, Range(0f, 1f)] private float lowSuspicionSpawnChance = 0.5f;

    private const string NPC_ID = "Neighbour";

    private NPCDayScheduler scheduler;

    private int visitSlots;
    private bool hasMetPlayer;
    private GameObject activeNeighbour;

    private void Awake()
    {
        scheduler = FindAnyObjectByType<NPCDayScheduler>();

        if (scheduler == null)
        {
            Debug.LogError("[NeighbourSpawner] NPCDayScheduler not found!");
            return;
        }

        scheduler.RegisterEvent(
            NPC_ID,
            "FirstMeeting",
            minFirstDay,
            maxFirstDay
        );

        visitSlots = Mathf.Max(
            highSuspicionDialogues != null
                ? highSuspicionDialogues.Length : 0,

            lowSuspicionDialogues != null
                ? lowSuspicionDialogues.Length : 0
        );

        for (int i = 0; i < visitSlots; i++)
        {
            scheduler.RegisterEvent(
                NPC_ID,
                "Visit_" + i,
                maxFirstDay + 1,
                finalDay - 1
            );
        }

        scheduler.RegisterEvent(
            NPC_ID,
            "Ending",
            finalDay,
            finalDay
        );
    }

    private void OnEnable()
    {
        GameEvents.OnDayStarted += HandleDayStarted;
        GameEvents.OnDayEnded += HandleDayEnded;
    }

    private void OnDisable()
    {
        GameEvents.OnDayStarted -= HandleDayStarted;
        GameEvents.OnDayEnded -= HandleDayEnded;
    }

    private void HandleDayStarted(int day)
    {
        if (scheduler == null)
            return;

        if (day == scheduler.GetScheduledDay(NPC_ID, "Ending"))
        {
            float suspicion =
                SuspicionManager.Instance.GetSuspicionLevel(NPC_ID);

            DialogueData endingDialogue =
                suspicion >= endingSuspicionThreshold
                ? endingArrestDialogue
                : endingBestFriendsDialogue;

            SpawnNeighbour(
                endingDialogue,
                null,
                playerDoorPoint,
                true
            );

            return;
        }

        if (!hasMetPlayer)
        {
            if (day == scheduler.GetScheduledDay(NPC_ID, "FirstMeeting"))
            {
                SpawnNeighbour(
                    firstMeetingDialogue,
                    firstMeetingPresentPrefab,
                    playerDoorPoint
                );
            }

            return;
        }

        for (int i = 0; i < visitSlots; i++)
        {
            if (day != scheduler.GetScheduledDay(
                NPC_ID, "Visit_" + i))
                continue;

            TrySpawnVisit();
            break;
        }
    }

    private void TrySpawnVisit()
    {
        if (activeNeighbour != null)
            return;

        float suspicion =
            SuspicionManager.Instance.GetSuspicionLevel(NPC_ID);

        float spawnChance =
            suspicion >= highSuspicionThreshold
            ? highSuspicionSpawnChance
            : lowSuspicionSpawnChance;

        if (Random.value > spawnChance)
            return;

        DialogueData dialogue = null;
        GameObject present = null;
        Transform destination;

        if (suspicion >= highSuspicionThreshold)
        {
            destination = snoopPoint;

            if (highSuspicionDialogues != null &&
                highSuspicionDialogues.Length > 0)
            {
                dialogue = highSuspicionDialogues[
                    Random.Range(0, highSuspicionDialogues.Length)
                ];
            }

            if (highSuspicionPresents != null &&
                highSuspicionPresents.Length > 0)
            {
                present = highSuspicionPresents[
                    Random.Range(0, highSuspicionPresents.Length)
                ];
            }
        }
        else
        {
            destination = playerDoorPoint;

            if (lowSuspicionDialogues != null &&
                lowSuspicionDialogues.Length > 0)
            {
                dialogue = lowSuspicionDialogues[
                    Random.Range(0, lowSuspicionDialogues.Length)
                ];
            }

            if (lowSuspicionPresents != null &&
                lowSuspicionPresents.Length > 0)
            {
                present = lowSuspicionPresents[
                    Random.Range(0, lowSuspicionPresents.Length)
                ];
            }
        }

        SpawnNeighbour(dialogue, present, destination);
    }

    private void SpawnNeighbour(
        DialogueData dialogue,
        GameObject present,
        Transform destination,
        bool isEndingVisit = false)
    {
        if (activeNeighbour != null)
            return;

        activeNeighbour = Instantiate(
            neighbourPrefab,
            neighbourHousePoint.position,
            neighbourHousePoint.rotation
        );

        NeighbourNPC neighbourScript =
            activeNeighbour.GetComponent<NeighbourNPC>();

        if (neighbourScript != null)
        {
            neighbourScript.Setup(
                dialogue,
                present,
                destination,
                neighbourHousePoint,
                isEndingVisit
            );
        }

        Debug.Log("[NeighbourSpawner] Neighbour spawned!");
    }

    private void HandleDayEnded(int day)
    {
        if (activeNeighbour != null)
        {
            Destroy(activeNeighbour);
            activeNeighbour = null;
        }
    }

    public void MarkAsMet()
    {
        hasMetPlayer = true;
        NotifyDialogueFinished();
    }

    // Call this whenever a Neighbour dialogue finishes.
    public void NotifyDialogueFinished()
    {
        if (MomCallSpawner.Instance != null)
        {
            MomCallSpawner.Instance.NotifyNpcDialogueFinished();
        }
    }
}