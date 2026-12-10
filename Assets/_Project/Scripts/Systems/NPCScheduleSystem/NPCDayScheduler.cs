
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class NPCScheduledDay
{
    public string npcId;
    public string eventId;
    public int day;

    public NPCScheduledDay(string npc, string eventName, int assignedDay)
    {
        npcId = npc;
        eventId = eventName;
        day = assignedDay;
    }
}

public class NPCDayScheduler : MonoBehaviour, ISaveable
{
    public static NPCDayScheduler Instance { get; private set; }

    private const int MinimumDaysBetweenSameNPC = 2;

    private const string MomNpcId = "Mom";
    private const string MomRegularPrefix = "Regular_";

    private class ScheduleRequest
    {
        public string npcId;
        public string eventId;
        public int minDay;
        public int maxDay;
        public int sequenceIndex;
    }

    private readonly List<ScheduleRequest> requests =
        new List<ScheduleRequest>();

    private List<NPCScheduledDay> scheduledEvents =
        new List<NPCScheduledDay>();

    private bool generated;
    private bool generationFailed;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void RegisterEvent(
        string npcId,
        string eventId,
        int minDay,
        int maxDay)
    {
        if (generated)
        {
            Debug.LogWarning(
                $"[NPC Scheduler] Cannot register {npcId}/{eventId}. " +
                "Schedule already generated."
            );
            return;
        }

        if (minDay > maxDay)
        {
            Debug.LogError(
                $"[NPC Scheduler] Invalid range for {npcId}/{eventId}."
            );
            return;
        }

        if (requests.Exists(x =>
            x.npcId == npcId && x.eventId == eventId))
            return;

        int sequence = 0;

        foreach (ScheduleRequest existing in requests)
        {
            if (existing.npcId == npcId)
                sequence++;
        }

        requests.Add(new ScheduleRequest
        {
            npcId = npcId,
            eventId = eventId,
            minDay = minDay,
            maxDay = maxDay,
            sequenceIndex = sequence
        });
    }

    private void EnsureGenerated()
    {
        if (!generated && !generationFailed)
            GenerateSchedule();
    }

    public void GenerateSchedule()
    {
        if (generated || generationFailed)
            return;

        if (!TryGenerateSchedule())
        {
            generationFailed = true;

            Debug.LogError(
                "[NPC Scheduler] Could not generate a valid schedule. " +
                "The event ranges, spacing, or story order rules conflict."
            );

            Debug.LogError(
                $"Total registered events: {requests.Count}"
            );

            foreach (ScheduleRequest request in requests)
            {
                Debug.LogWarning(
                    $"{request.npcId}/{request.eventId}: " +
                    $"Days {request.minDay}-{request.maxDay}, " +
                    $"Order {request.sequenceIndex}"
                );
            }

            return;
        }

        generated = true;

        scheduledEvents.Sort((a, b) =>
        {
            int dayComparison = a.day.CompareTo(b.day);

            if (dayComparison != 0)
                return dayComparison;

            return string.Compare(
                a.npcId,
                b.npcId,
                System.StringComparison.Ordinal
            );
        });

        HashSet<int> occupiedDays = new HashSet<int>();

        foreach (NPCScheduledDay entry in scheduledEvents)
        {
            occupiedDays.Add(entry.day);

            Debug.Log(
                $"Day {entry.day}: {entry.npcId} - {entry.eventId}"
            );
        }

        Debug.Log(
            $"[NPC Scheduler] Schedule generated. " +
            $"{occupiedDays.Count} unique days used for " +
            $"{scheduledEvents.Count} events."
        );
    }

    private bool TryGenerateSchedule()
    {
        scheduledEvents.Clear();

        List<ScheduleRequest> shuffledRequests =
            new List<ScheduleRequest>(requests);

        for (int i = 0; i < shuffledRequests.Count; i++)
        {
            int randomIndex = Random.Range(
                i,
                shuffledRequests.Count
            );

            ScheduleRequest temp = shuffledRequests[i];
            shuffledRequests[i] = shuffledRequests[randomIndex];
            shuffledRequests[randomIndex] = temp;
        }

        shuffledRequests.Sort((a, b) =>
        {
            int rangeA = a.maxDay - a.minDay;
            int rangeB = b.maxDay - b.minDay;

            return rangeA.CompareTo(rangeB);
        });

        List<NPCScheduledDay> bestSchedule =
            new List<NPCScheduledDay>();

        int bestOccupiedDayCount = -1;

        AssignDays(
            0,
            shuffledRequests,
            new HashSet<int>(),
            bestSchedule,
            ref bestOccupiedDayCount
        );

        if (bestSchedule.Count != requests.Count)
            return false;

        scheduledEvents.Clear();
        scheduledEvents.AddRange(bestSchedule);

        return true;
    }

    private void AssignDays(
        int index,
        List<ScheduleRequest> sortedRequests,
        HashSet<int> occupiedDays,
        List<NPCScheduledDay> bestSchedule,
        ref int bestOccupiedDayCount)
    {
        if (occupiedDays.Count + sortedRequests.Count - index
            <= bestOccupiedDayCount)
        {
            return;
        }

        if (index >= sortedRequests.Count)
        {
            if (occupiedDays.Count > bestOccupiedDayCount)
            {
                bestOccupiedDayCount = occupiedDays.Count;

                bestSchedule.Clear();

                foreach (NPCScheduledDay entry in scheduledEvents)
                {
                    bestSchedule.Add(
                        new NPCScheduledDay(
                            entry.npcId,
                            entry.eventId,
                            entry.day
                        )
                    );
                }
            }

            return;
        }

        ScheduleRequest request = sortedRequests[index];

        List<int> availableDays = new List<int>();

        for (int day = request.minDay; day <= request.maxDay; day++)
        {
            if (!CanAssignNpcDay(request, day))
                continue;

            availableDays.Add(day);
        }

        for (int i = 0; i < availableDays.Count; i++)
        {
            int randomIndex = Random.Range(
                i,
                availableDays.Count
            );

            int temp = availableDays[i];
            availableDays[i] = availableDays[randomIndex];
            availableDays[randomIndex] = temp;
        }

        foreach (int day in availableDays)
        {
            bool addedDay = occupiedDays.Add(day);

            scheduledEvents.Add(
                new NPCScheduledDay(
                    request.npcId,
                    request.eventId,
                    day
                )
            );

            AssignDays(
                index + 1,
                sortedRequests,
                occupiedDays,
                bestSchedule,
                ref bestOccupiedDayCount
            );

            scheduledEvents.RemoveAt(scheduledEvents.Count - 1);

            if (addedDay)
                occupiedDays.Remove(day);
        }
    }

    private bool CanAssignNpcDay(
        ScheduleRequest request,
        int day)
    {
        foreach (NPCScheduledDay existing in scheduledEvents)
        {
            if (existing.npcId != request.npcId)
                continue;

            ScheduleRequest existingRequest = requests.Find(
                x => x.npcId == existing.npcId &&
                     x.eventId == existing.eventId
            );

            if (existingRequest == null)
                continue;

            if (Mathf.Abs(day - existing.day) <
                MinimumDaysBetweenSameNPC)
            {
                return false;
            }

            if (existingRequest.sequenceIndex <
                request.sequenceIndex)
            {
                if (day <= existing.day)
                    return false;
            }
            else if (existingRequest.sequenceIndex >
                     request.sequenceIndex)
            {
                if (day >= existing.day)
                    return false;
            }
        }

        if (!CanAssignMomDay(request, day))
            return false;

        return true;
    }

    private bool CanAssignMomDay(
        ScheduleRequest request,
        int day)
    {
        if (!TryGetMomRegularIndex(request, out int currentIndex))
            return true;

        foreach (NPCScheduledDay existing in scheduledEvents)
        {
            if (!TryGetMomRegularIndex(
                existing,
                out int existingIndex))
            {
                continue;
            }

            if (existingIndex < currentIndex &&
                day <= existing.day)
            {
                return false;
            }

            if (existingIndex > currentIndex &&
                day >= existing.day)
            {
                return false;
            }
        }

        return true;
    }

    private bool TryGetMomRegularIndex(
        ScheduleRequest request,
        out int index)
    {
        index = -1;

        if (request.npcId != MomNpcId ||
            !request.eventId.StartsWith(MomRegularPrefix))
        {
            return false;
        }

        string number = request.eventId.Substring(
            MomRegularPrefix.Length
        );

        return int.TryParse(number, out index);
    }

    private bool TryGetMomRegularIndex(
        NPCScheduledDay entry,
        out int index)
    {
        index = -1;

        if (entry.npcId != MomNpcId ||
            !entry.eventId.StartsWith(MomRegularPrefix))
        {
            return false;
        }

        string number = entry.eventId.Substring(
            MomRegularPrefix.Length
        );

        return int.TryParse(number, out index);
    }

    public int GetScheduledDay(string npcId, string eventId)
    {
        EnsureGenerated();

        if (!generated)
            return -1;

        NPCScheduledDay entry = scheduledEvents.Find(
            x => x.npcId == npcId &&
                 x.eventId == eventId
        );

        return entry != null ? entry.day : -1;
    }

    public bool IsScheduledToday(
        string npcId,
        string eventId,
        int currentDay)
    {
        return GetScheduledDay(npcId, eventId) == currentDay;
    }

    public bool IsDayAvailableFor(string npcId, int day)
    {
        EnsureGenerated();

        if (!generated)
            return false;

        foreach (NPCScheduledDay entry in scheduledEvents)
        {
            if (entry.day == day && entry.npcId != npcId)
                return false;
        }

        return true;
    }

    public void SaveData(GameSaveData saveData)
    {
        EnsureGenerated();

        saveData.npcSchedule = new List<NPCScheduledDay>();

        if (!generated)
            return;

        foreach (NPCScheduledDay entry in scheduledEvents)
        {
            saveData.npcSchedule.Add(
                new NPCScheduledDay(
                    entry.npcId,
                    entry.eventId,
                    entry.day
                )
            );
        }
    }

    public void LoadData(GameSaveData saveData)
    {
        scheduledEvents.Clear();

        generated = false;
        generationFailed = false;

        if (saveData == null ||
            saveData.npcSchedule == null ||
            saveData.npcSchedule.Count == 0)
        {
            Debug.LogWarning(
                "[NPC Scheduler] No saved schedule found. " +
                "A new schedule will be generated."
            );

            return;
        }

        foreach (NPCScheduledDay entry in saveData.npcSchedule)
        {
            scheduledEvents.Add(
                new NPCScheduledDay(
                    entry.npcId,
                    entry.eventId,
                    entry.day
                )
            );
        }

        generated = true;

        scheduledEvents.Sort((a, b) =>
        {
            int comparison = a.day.CompareTo(b.day);

            if (comparison != 0)
                return comparison;

            return string.Compare(
                a.npcId,
                b.npcId,
                System.StringComparison.Ordinal
            );
        });

        Debug.Log(
            $"[NPC Scheduler] Loaded existing schedule. " +
            $"{scheduledEvents.Count} events restored."
        );

        foreach (NPCScheduledDay entry in scheduledEvents)
        {
            Debug.Log(
                $"Loaded Day {entry.day}: " +
                $"{entry.npcId} - {entry.eventId}"
            );
        }
    }

    public void ResetSchedule()
    {
        scheduledEvents.Clear();

        generated = false;
        generationFailed = false;

        Debug.Log("[NPC Scheduler] Schedule reset.");
    }
}