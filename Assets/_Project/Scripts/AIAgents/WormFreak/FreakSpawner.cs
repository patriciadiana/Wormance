
using System.Collections.Generic;
using UnityEngine;

public enum FreakMode
{
    FirstMeeting,
    SecondVisit,
    Offer,
    Ending,
    Visit
}

public class FreakSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject freakPrefab;
    [SerializeField] private Transform freakHousePoint;
    [SerializeField] private Transform playerDoorPoint;
    [SerializeField] private List<Transform> stalkPoints;

    [Header("First Meeting")]
    [SerializeField] private DialogueData firstMeetingDialogue;
    [SerializeField] private GameObject firstMeetingPresentPrefab;

    [Header("Second Visit")]
    [SerializeField] private DialogueData secondVisitDialogue;

    [Header("Story: Offer")]
    [SerializeField] private DialogueData offerDialogue;
    [SerializeField] private int advanceChoiceIndex = 1;

    [Header("Regular Visit")]
    [SerializeField] private DialogueData visitDialogue;

    [Header("Settings")]
    [SerializeField] private int minFirstDay = 2;
    [SerializeField] private int maxFirstDay = 7;
    [SerializeField] private float highSuspicionThreshold = 50f;
    [SerializeField] private int visitEveryDays = 2;

    private const string NPC_ID = "Freak";
    private const int LAST_REGULAR_DAY = 9;

    private NPCDayScheduler scheduler;

    private bool hasMetPlayer;
    private bool hasHadSecondVisit;
    private bool visitsStopped;

    private bool maxSuspicionStalkVisitPending;
    private bool maxSuspicionEndingVisitPending;
    private bool isMaxSuspicionStalkVisit;

    private GameObject activefreak;

    private int currentDay;
    private int lastTalkDay = -1;
    private int visitSlotCount;

    private FreakMode currentMode;

    private FreakMode? pendingMode;
    private int pendingDay;

    public bool HasActiveFreak => activefreak != null;

    public void StopVisits()
{
    Debug.LogWarning(
        "[FreakSpawner DEBUG] StopVisits() CALLED! " +
        "Caller:\n" + System.Environment.StackTrace
    );

    visitsStopped = true;
}

    private void Awake()
    {
        scheduler = FindAnyObjectByType<NPCDayScheduler>();

        if (scheduler == null)
        {
            Debug.LogError("[FreakSpawner] NPCDayScheduler not found!");
            return;
        }

        scheduler.RegisterEvent(
            NPC_ID,
            "FirstMeeting",
            minFirstDay,
            maxFirstDay
        );

        int interval = Mathf.Max(1, visitEveryDays);
        int windowStart = maxFirstDay + 1;

        while (windowStart <= LAST_REGULAR_DAY)
        {
            int windowEnd = Mathf.Min(
                windowStart + interval - 1,
                LAST_REGULAR_DAY
            );

            scheduler.RegisterEvent(
                NPC_ID,
                "Visit_" + visitSlotCount,
                windowStart,
                windowEnd
            );

            visitSlotCount++;
            windowStart += interval;
        }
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
        currentDay = day;

        Debug.Log(
            $"[FreakSpawner DEBUG] DAY STARTED: {day} | " +
            $"Met: {hasMetPlayer} | " +
            $"Stopped: {visitsStopped} | " +
            $"Active Freak: {activefreak != null} | " +
            $"Last Talk Day: {lastTalkDay} | " +
            $"Stalk Pending: {maxSuspicionStalkVisitPending} | " +
            $"Ending Pending: {maxSuspicionEndingVisitPending} | " +
            $"Is Stalk Visit: {isMaxSuspicionStalkVisit} | " +
            $"Pending Mode: {pendingMode}"
        );

        if (scheduler == null)
            return;

        if (visitsStopped &&
            !maxSuspicionStalkVisitPending &&
            !maxSuspicionEndingVisitPending)
        {
            Debug.LogWarning(
                $"[FreakSpawner DEBUG] Normal visits stopped, " +
                $"but no special 100 suspicion visit is pending. Day: {day}"
            );

            return;
        }

        if (visitsStopped)
        {
            Debug.LogWarning(
                $"[FreakSpawner DEBUG] OVERRIDING StopVisits because " +
                $"the 100 suspicion sequence is pending! Day: {day}"
            );
        }

        if (maxSuspicionEndingVisitPending ||
            maxSuspicionStalkVisitPending)
        {
            Debug.Log(
                $"[FreakSpawner DEBUG] Checking special 100 suspicion visit slots. " +
                $"Slot count: {visitSlotCount}"
            );

            for (int i = 0; i < visitSlotCount; i++)
            {
                int scheduledDay = scheduler.GetScheduledDay(
                    NPC_ID,
                    "Visit_" + i
                );

                Debug.Log(
                    $"[FreakSpawner DEBUG] Visit_{i} scheduled for day {scheduledDay}. " +
                    $"Current day: {day}"
                );

                if (day != scheduledDay)
                    continue;

                Debug.Log(
                    $"[FreakSpawner DEBUG] MATCH FOUND: Visit_{i} on day {day}. " +
                    $"Stalk pending: {maxSuspicionStalkVisitPending} | " +
                    $"Ending pending: {maxSuspicionEndingVisitPending}"
                );

                if (maxSuspicionEndingVisitPending)
                {
                    maxSuspicionEndingVisitPending = false;

                    Debug.Log(
                        "[FreakSpawner DEBUG] Starting the 100 suspicion ending."
                    );

                    FindAnyObjectByType<FreakEnding>()
                        ?.StartChoiceEnding();

                    return;
                }

                if (maxSuspicionStalkVisitPending)
                {
                    Debug.Log(
                        "[FreakSpawner DEBUG] Starting the special worm stalking visit."
                    );

                    maxSuspicionStalkVisitPending = false;
                    isMaxSuspicionStalkVisit = true;

                    SpawnFreak(
                        FreakMode.Visit,
                        visitDialogue,
                        null
                    );

                    return;
                }
            }

            Debug.LogWarning(
                $"[FreakSpawner DEBUG] No special visit matched day {day}. " +
                "The 100 suspicion sequence remains pending."
            );
        }

        if (hasMetPlayer && pendingMode.HasValue && day >= pendingDay)
        {
            Debug.Log(
                $"[FreakSpawner DEBUG] Normal pending story event reached. " +
                $"Mode: {pendingMode} | Pending day: {pendingDay}"
            );

            if (!scheduler.IsDayAvailableFor(NPC_ID, day))
            {
                pendingDay = day + 1;

                Debug.LogWarning(
                    $"[FreakSpawner DEBUG] Day {day} unavailable. " +
                    $"Rescheduling pending event to day {pendingDay}."
                );

                return;
            }

            if (pendingMode.Value == FreakMode.Ending)
            {
                pendingMode = null;

                FindAnyObjectByType<FreakEnding>()
                    ?.StartChoiceEnding();

                return;
            }

            pendingMode = null;

            SpawnFreak(
                FreakMode.Offer,
                offerDialogue,
                null
            );

            return;
        }

        int firstMeetingDay = scheduler.GetScheduledDay(
            NPC_ID,
            "FirstMeeting"
        );

        Debug.Log(
            $"[FreakSpawner DEBUG] First meeting scheduled day: {firstMeetingDay}"
        );

        if (day == firstMeetingDay && !hasMetPlayer)
        {
            Debug.Log("[FreakSpawner DEBUG] First meeting condition matched.");

            SpawnFreak(
                FreakMode.FirstMeeting,
                firstMeetingDialogue,
                firstMeetingPresentPrefab
            );

            return;
        }

        for (int i = 0; i < visitSlotCount; i++)
        {
            int scheduledDay = scheduler.GetScheduledDay(
                NPC_ID,
                "Visit_" + i
            );

            Debug.Log(
                $"[FreakSpawner DEBUG] Normal check Visit_{i}: " +
                $"scheduled day {scheduledDay}, current day {day}"
            );

            if (day != scheduledDay)
                continue;

            Debug.Log(
                $"[FreakSpawner DEBUG] Normal visit matched Visit_{i}. " +
                $"Met: {hasMetPlayer} | Second visit completed: {hasHadSecondVisit}"
            );

            if (!hasMetPlayer)
            {
                SpawnFreak(
                    FreakMode.FirstMeeting,
                    firstMeetingDialogue,
                    firstMeetingPresentPrefab
                );
            }
            else if (!hasHadSecondVisit)
            {
                SpawnFreak(
                    FreakMode.SecondVisit,
                    secondVisitDialogue,
                    null
                );
            }
            else
            {
                SpawnFreak(
                    FreakMode.Visit,
                    visitDialogue,
                    null
                );
            }

            break;
        }
    }

    private void SpawnFreak(
        FreakMode mode,
        DialogueData dialogue,
        GameObject present)
    {
        Debug.Log(
            $"[FreakSpawner DEBUG] SpawnFreak called. " +
            $"Mode: {mode} | Day: {currentDay} | " +
            $"Active Freak: {activefreak != null} | " +
            $"Last Talk Day: {lastTalkDay} | " +
            $"Dialogue: {(dialogue != null ? dialogue.name : "NULL")} | " +
            $"Prefab: {(freakPrefab != null ? freakPrefab.name : "NULL")}"
        );

        if (activefreak != null)
        {
            Debug.LogWarning(
                "[FreakSpawner DEBUG] SPAWN BLOCKED: An active Freak already exists."
            );
            return;
        }

        if (currentDay == lastTalkDay)
        {
            Debug.LogWarning(
                $"[FreakSpawner DEBUG] SPAWN BLOCKED: Already talked today. " +
                $"Current day: {currentDay}, Last talk day: {lastTalkDay}"
            );
            return;
        }

        if (freakPrefab == null)
        {
            Debug.LogError("[FreakSpawner DEBUG] SPAWN FAILED: Freak prefab is NULL.");
            return;
        }

        if (freakHousePoint == null)
        {
            Debug.LogError("[FreakSpawner DEBUG] SPAWN FAILED: Freak house point is NULL.");
            return;
        }

        activefreak = Instantiate(
            freakPrefab,
            freakHousePoint.position,
            freakHousePoint.rotation
        );

        Debug.Log(
            $"[FreakSpawner DEBUG] Instantiate completed. " +
            $"Object: {(activefreak != null ? activefreak.name : "NULL")}"
        );

        currentMode = mode;

        FreakNPC freakScript =
            activefreak.GetComponent<FreakNPC>();

        if (freakScript == null)
        {
            Debug.LogError(
                "[FreakSpawner DEBUG] SPAWNED OBJECT HAS NO FreakNPC COMPONENT!"
            );
            return;
        }

        if (mode == FreakMode.FirstMeeting)
        {
            freakScript.Setup(
                dialogue,
                present,
                playerDoorPoint
            );
        }
        else
        {
            Debug.Log(
                $"[FreakSpawner DEBUG] Configuring stalking. " +
                $"Stalk points: {(stalkPoints != null ? stalkPoints.Count : 0)} | " +
                $"Threshold: {highSuspicionThreshold}"
            );

            freakScript.ConfigureStalking(
                stalkPoints,
                highSuspicionThreshold
            );

            freakScript.SetupFollowWorm(
                dialogue,
                playerDoorPoint
            );
        }

        if (mode == FreakMode.SecondVisit)
        {
            hasHadSecondVisit = true;
        }

        Debug.Log(
            $"[FreakSpawner] Freak successfully spawned in {mode} mode on day {currentDay}!"
        );
    }

    private void HandleDayEnded(int day)
    {
        if (activefreak != null)
        {
            Destroy(activefreak);
            activefreak = null;
        }
    }

    public void MarkAsMet()
    {
        hasMetPlayer = true;
    }

    public void OnDialogueFinished(int chosenIndex)
    {
        lastTalkDay = currentDay;

        if (MomCallSpawner.Instance != null)
        {
            MomCallSpawner.Instance.NotifyNpcDialogueFinished();
        }

        float suspicion =
            SuspicionManager.Instance.GetSuspicionLevel("Jeremy");
        Debug.Log(
    $"[FreakSpawner DEBUG] Dialogue finished. " +
    $"Day: {currentDay} | Mode: {currentMode} | " +
    $"Choice: {chosenIndex} | Suspicion: {suspicion} | " +
    $"Stalk pending: {maxSuspicionStalkVisitPending} | " +
    $"Ending pending: {maxSuspicionEndingVisitPending} | " +
    $"Is special stalk visit: {isMaxSuspicionStalkVisit}"
);

        if (isMaxSuspicionStalkVisit)
        {
            isMaxSuspicionStalkVisit = false;
            maxSuspicionEndingVisitPending = true;
            pendingMode = null;

            Debug.Log(
                "[FreakSpawner] 100 suspicion stalking visit completed. " +
                "Ending queued for the next scheduled visit."
            );

            return;
        }

        if (suspicion >= 100f &&
            !maxSuspicionStalkVisitPending &&
            !maxSuspicionEndingVisitPending)
        {
            maxSuspicionStalkVisitPending = true;
            pendingMode = null;

            Debug.Log(
                "[FreakSpawner] Suspicion reached 100. " +
                "Worm stalking queued for the next scheduled visit."
            );

            return;
        }
        Debug.Log(
    $"[FreakSpawner DEBUG] SPECIAL VISIT QUEUED. " +
    $"Next scheduled Freak visits:"
);

        for (int i = 0; i < visitSlotCount; i++)
        {
            Debug.Log(
                $"[FreakSpawner DEBUG] Visit_{i}: " +
                scheduler.GetScheduledDay(NPC_ID, "Visit_" + i)
            );
        }

        bool advance = chosenIndex == advanceChoiceIndex;

        if (currentMode == FreakMode.Offer)
        {
            pendingMode = null;
        }

        if (!advance)
            return;

        if (currentMode == FreakMode.SecondVisit)
        {
            pendingMode = FreakMode.Offer;
            pendingDay = currentDay + 1;

            Debug.Log("[FreakSpawner] Offer queued for next day.");
        }
        else if (currentMode == FreakMode.Offer)
        {
            pendingMode = FreakMode.Ending;
            pendingDay = currentDay + 1;

            Debug.Log("[FreakSpawner] Ending queued for next day.");
        }

        Debug.Log(
            $"[Jeremy Story Debug] Mode: {currentMode}, " +
            $"Chosen: {chosenIndex}, " +
            $"HasSecondVisit: {hasHadSecondVisit}, " +
            $"Pending: {pendingMode}"
        );
    }
}
