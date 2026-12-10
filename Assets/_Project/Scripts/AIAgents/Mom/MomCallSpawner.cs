
using System.Collections;
using UnityEngine;

public class MomCallSpawner : MonoBehaviour
{
    public static MomCallSpawner Instance { get; private set; }

    [Header("Reference")]
    [SerializeField] private MomPhoneCall phone;

    [Header("Call Days")]
    [SerializeField] private int minDay = 1;
    [SerializeField] private int maxDay = 7;

    [Header("Regular Dialogues")]
    [SerializeField] private DialogueData[] momDialogues;

    [Header("Conditioned Dialogues")]
    [SerializeField] private DialogueData[] suspicionDialogues;
    [SerializeField] private float suspicionThreshold = 30f;

    private const string NPC_ID = "Mom";

    private NPCDayScheduler scheduler;

    private bool hasCalledToday;
    private bool isRingingScheduled;

    private int currentSuspicionCallIndex;

    private bool[] regularCallUsed;

    private void Awake()
    {
        Instance = this;

        scheduler = FindAnyObjectByType<NPCDayScheduler>();

        if (scheduler == null)
        {
            Debug.LogError("[MomCallSpawner] NPCDayScheduler not found!");
            return;
        }

        int regularCount = momDialogues != null
            ? momDialogues.Length : 0;

        regularCallUsed = new bool[regularCount];

        // Only regular calls use the shared schedule.
        for (int i = 0; i < regularCount; i++)
        {
            scheduler.RegisterEvent(
                NPC_ID,
                "Regular_" + i,
                minDay,
                maxDay
            );
        }

        // Suspicion calls are deliberately NOT registered.
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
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
        hasCalledToday = false;

        if (scheduler == null || regularCallUsed == null)
            return;

        for (int i = 0; i < regularCallUsed.Length; i++)
        {
            if (regularCallUsed[i])
                continue;

            int scheduledDay = scheduler.GetScheduledDay(
                NPC_ID,
                "Regular_" + i
            );

            if (day == scheduledDay)
            {
                regularCallUsed[i] = true;
                StartCall(momDialogues[i], false);
                return;
            }
        }
    }

    // Called after a Neighbour or Freak dialogue finishes.
    public void NotifyNpcDialogueFinished()
    {
        TrySuspicionCall();
    }

    private void TrySuspicionCall()
    {
        if (suspicionDialogues == null)
            return;

        if (currentSuspicionCallIndex >= suspicionDialogues.Length)
            return;

        if (SuspicionManager.Instance == null)
            return;

        if (hasCalledToday || isRingingScheduled)
            return;

        DialogueData dialogue =
            suspicionDialogues[currentSuspicionCallIndex];

        if (dialogue == null)
            return;

        float suspicion =
            SuspicionManager.Instance.GetSuspicionLevel(dialogue.npcId);

        if (suspicion <= suspicionThreshold)
            return;

        StartCall(dialogue, true);
    }

    private void StartCall(DialogueData dialogue, bool isSuspicionCall)
    {
        if (dialogue == null || hasCalledToday || isRingingScheduled)
            return;

        StartCoroutine(
            RingPhoneAfterDelay(dialogue, isSuspicionCall)
        );
    }

    private IEnumerator RingPhoneAfterDelay(
        DialogueData dialogue,
        bool isSuspicionCall)
    {
        if (isRingingScheduled)
            yield break;

        isRingingScheduled = true;

        float delay = Random.Range(5f, 10f);
        yield return new WaitForSeconds(delay);

        if (GameStateMachine.Instance != null &&
            !GameStateMachine.Instance.IsPlaying)
        {
            isRingingScheduled = false;
            yield break;
        }

        if (phone != null && !hasCalledToday)
        {
            phone.StartRinging(dialogue);
            hasCalledToday = true;

            if (isSuspicionCall)
            {
                currentSuspicionCallIndex++;
            }
        }

        isRingingScheduled = false;
    }

    private void HandleDayEnded(int day)
    {
    }
}
