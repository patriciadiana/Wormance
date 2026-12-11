using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

public class WormAI : MonoBehaviour, IVisitable, IInteractable
{
    private NavMeshAgent _agent;
    private DoorInteraction _doorBeingOpened;
    private DoorInteraction _doorToReach;
    private Vector3 _doorApproachPosition;
    private Transform _roamTarget;
    private float _roamTargetExpiresAt;
    private float _baseAgentSpeed;
    private float _doorRouteWarningExpiresAt;
    private float _navigationWarningExpiresAt;
    private Collider[] _indoorAreaColliders;
    private Coroutine _sleepCoroutine;
    private Coroutine _eatingCoroutine;
    private DayCycleSystem _dayCycle;
    private float _sleepDriftRemainder;
    private float _hungerDriftRemainder;
    private float _loveDriftRemainder;
    private float _happinessDriftRemainder;
    private float _sleepDecayDelayRemaining;
    private float _hungerDecayDelayRemaining;
    private float _loveDecayDelayRemaining;
    private float _happinessDecayDelayRemaining;
    private bool _criticalNeedsEndingStarted;
    private bool _sleepAnimationActive;
    private bool _warnedMissingSleepAnimationParameter;
    private readonly List<GameObject> _spawnedModifierPickups = new List<GameObject>();

    public GameObject boyfriend;

    // Kept for scene compatibility. The value is refreshed while the AI is running.
    public bool isBoyfriendInside;
    public MeshRenderer floorMeshRenderer;

    public List<GameObject> getModifierPickups = new List<GameObject>();

    [SerializeField] private BaseStats baseStats;
    [Header("Needs destinations")]
    [SerializeField] private Transform bed;
    [SerializeField] private Transform kitchenPoint;
    [SerializeField] private DoorInteraction frontDoor;
    [SerializeField] private DoorInteraction[] routeDoors;
    [SerializeField] private Transform[] indoorRoamPoints;
    [SerializeField] private Transform favouriteSpot;
    [SerializeField] private Transform[] outdoorRoamPoints;

    [Header("Decision thresholds")]
    [SerializeField] private int sleepThreshold = 30;
    [SerializeField] private int hungerThreshold = 70;
    [SerializeField] private int veryLowSocialThreshold = 30;
    [SerializeField] private int upsetSocialThreshold = 60;
    [SerializeField] private int approachSocialThreshold = 80;
    [SerializeField] private float roamTargetDuration = 8f;
    [SerializeField] private int sleepRecoveryStepsPerDay = 10;
    [SerializeField] private int sleepRecoveryAmount = 20;
    [SerializeField, Min(1)] private int hungerRecoveryStepsPerDay = 10;

    [Header("Daily stat changes")]
    [SerializeField, Min(0f), Tooltip("Stat points changed over one full game day.")]
    private float sleepLossPerDay = 10f;
    [SerializeField, Min(0f), Tooltip("Stat points changed over one full game day.")]
    private float hungerIncreasePerDay = 15f;
    [SerializeField, Min(0f), Tooltip("Slow passive daily decay for each social stat.")]
    private float socialLossPerDay = 3f;
    [SerializeField, Min(0f)] private float statDecayDelayAfterCare = 30f;
    [SerializeField, Min(0)] private int sleepRecoveryAtDayStart = 5;
    [SerializeField, Min(0)] private int hungerIncreaseAtDayStart = 10;
    [SerializeField, Min(1)] private int hungerRecoveryAmount = 20;
    [SerializeField, Range(1, 100)] private int criticalStatThreshold = 45;

    [Header("Mood movement")]
    [SerializeField, Range(0.1f, 2f)] private float sadSpeedMultiplier = 0.75f;
    [SerializeField, Range(0.1f, 2f)] private float happySpeedMultiplier = 1.2f;
    [SerializeField, Min(0f)] private float moodSpeedChangeRate = 3f;

    [Header("Sleep animation")]
    [SerializeField] private Animator wormAnimator;
    [SerializeField] private string sleepingAnimationParameter = "IsSleeping";

    [Header("Modifier pickup spawning")]
    [SerializeField] private StatModifierPickup[] modifierPickupPrefabs;
    [SerializeField] private Transform[] pickupSpawnPoints;
    [SerializeField, Min(0)] private int pickupsToSpawnPerDay = 2;
    [SerializeField, Range(1, 5)] private int maxActiveModifierPickups = 5;
    [SerializeField, Min(0f)] private float pickupSpawnRandomRadius = 2f;
    [SerializeField, Min(0.1f)] private float pickupSpawnNavMeshRadius = 2f;
    [SerializeField, Min(0f)] private float pickupSpawnHeight = 0.15f;

    public float distancerun = 4.0f;
    [SerializeField] private string interactPrompt = "Give item";

    // Set by other scripts (e.g. WormSad) to send the worm somewhere. Null = normal behaviour.
    public Transform OverrideDestination { get; set; }

    public Stats Stats { get; private set; }

    protected virtual void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        if (_agent != null)
        {
            ConfigureWormNavMeshAgent();
        }

        if (wormAnimator == null)
        {
            wormAnimator = GetComponentInChildren<Animator>(true);
        }

        if (baseStats == null)
        {
            Debug.LogError($"{nameof(baseStats)} is not assigned on {name}.", this);
            return;
        }
        ResolveSceneReferences();
        _dayCycle = FindAnyObjectByType<DayCycleSystem>();
        if (_dayCycle == null)
        {
            Debug.LogError($"{nameof(WormAI)} requires an active {nameof(DayCycleSystem)} for sleep timing.", this);
        }
        RefreshPlayerHouseState();
        Stats = new Stats(new StatsMediator(), baseStats);
    }

    private void OnEnable()
    {
        GameEvents.OnDayStarted += HandleDayStarted;
        if (Stats != null)
        {
            Stats.OnModifyRequested += HandleStatModifyRequested;
        }
    }

    private void OnDisable()
    {
        GameEvents.OnDayStarted -= HandleDayStarted;
        if (Stats != null)
        {
            Stats.OnModifyRequested -= HandleStatModifyRequested;
        }

        StopSleeping();
        StopEating();
    }

    public void Accept(IVisitor visitor) => visitor.Visit(this);

    public string GetPrompt()
    {
        PlayerHandInventory hand = FindPlayerHandInventory();
        if (hand == null) return null;

        GameObject held = hand.HeldPickup;
        if (held == null) return null;

        if (held.GetComponent<StatModifierPickup>() == null) return null;

        return interactPrompt;
    }

    private PlayerHandInventory FindPlayerHandInventory()
    {
        if (boyfriend != null)
        {
            var hand = boyfriend.GetComponent<PlayerHandInventory>();
            if (hand != null) return hand;

            hand = boyfriend.GetComponentInParent<PlayerHandInventory>();
            if (hand != null) return hand;
        }

        return FindAnyObjectByType<PlayerHandInventory>();
    }

    public void Interact(GameObject interactor)
    {
        // E interaction is intentionally separate from giving held item.
    }

    public void TryReceiveHeldItem(GameObject interactor)
    {
        Debug.Log("Trying to receive");
        if (interactor == null) return;

        PlayerHandInventory handInventory = interactor.GetComponent<PlayerHandInventory>();
        if (handInventory == null)
        {
            handInventory = interactor.GetComponentInParent<PlayerHandInventory>();
        }

        if (handInventory == null)
        {
            Debug.LogWarning($"[{nameof(WormAI)}] No {nameof(PlayerHandInventory)} found on interactor {interactor.name}.", interactor);
            return;
        }

        GameObject objReceived = handInventory.HeldPickup;

        if (objReceived == null)
        {
            return;
        }

        StatModifierPickup pickup = objReceived.GetComponent<StatModifierPickup>();

        Debug.Log(pickup);

        if (pickup == null)
        {
            return;
        }

        pickup.TryCollect(this);

        //return handInventory.TryGiveHeldPickupTo(this);
    }

    void Start()
    {
        _agent = GetComponent<NavMeshAgent>();
        if (_agent == null)
        {
            Debug.LogError($"{nameof(WormAI)} requires a {nameof(NavMeshAgent)} on {name}.", this);
            return;
        }

        // The Worm NavMesh was baked for the dedicated "Worm" agent type.
        // Configure it explicitly in case the scene component predates that agent.
        ConfigureWormNavMeshAgent();
        _agent.areaMask = NavMesh.AllAreas;
        _baseAgentSpeed = _agent.speed;
    }

    private void ConfigureWormNavMeshAgent()
    {
        // Matches the serialized Worm agent in ProjectSettings/NavMeshAreas.asset.
        _agent.agentTypeID = 1479372276;
    }

    private static void AddIndoorCollider(List<Collider> colliders, string objectName)
    {
        GameObject area = GameObject.Find(objectName);
        Collider collider = area != null ? area.GetComponent<Collider>() : null;
        if (collider != null)
        {
            colliders.Add(collider);
        }
    }

    void Update()
    {
        if (_agent == null || Stats == null)
        {
            return;
        }

        if (GameStateMachine.Instance != null && GameStateMachine.Instance.IsPlaying)
        {
            Stats.mediator.Update(Time.deltaTime);
            UpdateGradualStatChanges(Time.deltaTime);
            if (TryStartCriticalNeedsEnding())
            {
                return;
            }
        }

        UpdateMoodMovementSpeed();
        CollectNearbyModifierPickup();
        if (TryOpenNearbyDoor())
        {
            return;
        }

        RefreshPlayerHouseState();
        UpdateSleepingState();
        UpdateEatingState();

        // Needs have priority over social behaviour.
        if (Stats.Sleep < sleepThreshold && bed != null)
        {
            MoveToIndoorDestination(bed.position);
            return;
        }

        if (Stats.Hunger >= hungerThreshold && kitchenPoint != null)
        {
            MoveToIndoorDestination(kitchenPoint.position);
            return;
        }

        if (boyfriend == null)
        {
            MoveToClosestModifierPickup();
            return;
        }

        // Sent somewhere by another script (e.g. WormSad)
        if (OverrideDestination != null)
        {
            TrySetDestination(OverrideDestination.position);
            return;
        }

        int lowestSocialStat = Mathf.Min(Stats.Love, Stats.Happiness);
        if (lowestSocialStat < veryLowSocialThreshold)
        {
            MoveAwayFrom(boyfriend.transform.position);
            return;
        }

        int highestSocialStat = Mathf.Max(Stats.Love, Stats.Happiness);
        if (Stats.Love >= approachSocialThreshold &&
            Stats.Happiness >= approachSocialThreshold)
        {
            float distance = Vector3.Distance(transform.position, boyfriend.transform.position);
            if (distance > distancerun)
            {
                MoveTowards(boyfriend.transform.position);
            }

            return;
        }

        if (Stats.Love >= upsetSocialThreshold &&
            Stats.Happiness >= upsetSocialThreshold &&
            highestSocialStat < approachSocialThreshold)
        {
            MoveToRoamPoint();
            return;
        }

        MoveToRoamPoint();
    }

    private void RefreshPlayerHouseState()
    {
        if (boyfriend != null && floorMeshRenderer != null)
        {
            isBoyfriendInside = floorMeshRenderer.bounds.Contains(boyfriend.transform.position);
        }
    }

    private void UpdateGradualStatChanges(float deltaTime)
    {
        if (_dayCycle == null || _dayCycle.dayDuration <= 0f)
        {
            return;
        }

        float sleepDayFraction = GetDecayTime(ref _sleepDecayDelayRemaining, deltaTime) / _dayCycle.dayDuration;
        float hungerDayFraction = GetDecayTime(ref _hungerDecayDelayRemaining, deltaTime) / _dayCycle.dayDuration;
        float loveDayFraction = GetDecayTime(ref _loveDecayDelayRemaining, deltaTime) / _dayCycle.dayDuration;
        float happinessDayFraction = GetDecayTime(ref _happinessDecayDelayRemaining, deltaTime) / _dayCycle.dayDuration;

        ApplyGradualChange(StatsType.Sleep, ref _sleepDriftRemainder, -sleepLossPerDay * sleepDayFraction);
        ApplyGradualChange(StatsType.Hunger, ref _hungerDriftRemainder, hungerIncreasePerDay * hungerDayFraction);
        ApplyGradualChange(StatsType.Love, ref _loveDriftRemainder, -socialLossPerDay * loveDayFraction);
        ApplyGradualChange(StatsType.Happiness, ref _happinessDriftRemainder, -socialLossPerDay * happinessDayFraction);
    }

    private float GetDecayTime(ref float delayRemaining, float elapsed)
    {
        float delayedTime = Mathf.Min(delayRemaining, elapsed);
        delayRemaining -= delayedTime;
        return elapsed - delayedTime;
    }

    private void HandleStatModifyRequested(StatsType statType, int amount)
    {
        bool improvesNeed = statType switch
        {
            StatsType.Sleep => amount > 0,
            StatsType.Hunger => amount < 0,
            StatsType.Love => amount > 0,
            StatsType.Happiness => amount > 0,
            _ => false
        };

        if (!improvesNeed)
        {
            return;
        }

        switch (statType)
        {
            case StatsType.Sleep:
                _sleepDecayDelayRemaining = statDecayDelayAfterCare;
                break;
            case StatsType.Hunger:
                _hungerDecayDelayRemaining = statDecayDelayAfterCare;
                break;
            case StatsType.Love:
                _loveDecayDelayRemaining = statDecayDelayAfterCare;
                break;
            case StatsType.Happiness:
                _happinessDecayDelayRemaining = statDecayDelayAfterCare;
                break;
        }
    }

    private void ApplyGradualChange(StatsType statType, ref float remainder, float change)
    {
        int currentValue = GetStatValue(statType);
        if ((currentValue <= 0 && change < 0f) || (currentValue >= 100 && change > 0f))
        {
            remainder = 0f;
            return;
        }

        remainder += change;
        int wholeChange = (int)remainder;
        if (wholeChange == 0)
        {
            return;
        }

        Stats.Modify(statType, wholeChange);
        remainder -= wholeChange;

        int updatedValue = GetStatValue(statType);
        if ((updatedValue <= 0 && remainder < 0f) || (updatedValue >= 100 && remainder > 0f))
        {
            remainder = 0f;
        }
    }

    private int GetStatValue(StatsType statType)
    {
        return statType switch
        {
            StatsType.Sleep => Stats.Sleep,
            StatsType.Hunger => Stats.Hunger,
            StatsType.Love => Stats.Love,
            StatsType.Happiness => Stats.Happiness,
            _ => 0
        };
    }

    private void HandleDayStarted(int day)
    {
        SpawnModifierPickups();

        if (day <= 1 || Stats == null)
        {
            return;
        }

        Stats.Modify(StatsType.Sleep, sleepRecoveryAtDayStart);
        Stats.Modify(StatsType.Hunger, hungerIncreaseAtDayStart);
    }

    private void SpawnModifierPickups()
    {
        if (modifierPickupPrefabs == null || modifierPickupPrefabs.Length == 0)
        {
            return;
        }

        _spawnedModifierPickups.RemoveAll(pickup => pickup == null);

        if (getModifierPickups == null)
        {
            getModifierPickups = new List<GameObject>();
        }

        List<StatModifierPickup> availablePrefabs = new List<StatModifierPickup>();
        foreach (StatModifierPickup prefab in modifierPickupPrefabs)
        {
            if (prefab == null)
            {
                Debug.LogWarning($"A pickup prefab is not assigned on {name}.", this);
            }
            else
            {
                availablePrefabs.Add(prefab);
            }
        }

        if (availablePrefabs.Count == 0)
        {
            return;
        }

        int maximumActive = Mathf.Clamp(maxActiveModifierPickups, 1, 5);
        int availableSlots = Mathf.Max(0, maximumActive - _spawnedModifierPickups.Count);
        int pickupCount = Mathf.Min(Mathf.Max(0, pickupsToSpawnPerDay), availableSlots);

        for (int i = 0; i < pickupCount; i++)
        {
            if (!TryGetPickupSpawnPosition(out Vector3 spawnPosition))
            {
                Debug.LogWarning($"Could not find a NavMesh position to spawn pickups for {name}.", this);
                return;
            }

            StatModifierPickup prefab = availablePrefabs[Random.Range(0, availablePrefabs.Count)];
            StatModifierPickup spawnedPickup = Instantiate(
                prefab,
                spawnPosition,
                prefab.transform.rotation
            );
            _spawnedModifierPickups.Add(spawnedPickup.gameObject);
            getModifierPickups.Add(spawnedPickup.gameObject);
        }
    }

    private bool TryGetPickupSpawnPosition(out Vector3 spawnPosition)
    {
        List<Transform> candidates = new List<Transform>();
        AddValidPoints(candidates, pickupSpawnPoints);
        if (candidates.Count == 0)
        {
            AddValidPoints(candidates, GetRoamPoints());
        }

        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = _agent != null ? _agent.agentTypeID : 0,
            areaMask = _agent != null ? _agent.areaMask : NavMesh.AllAreas
        };

        int attempts = Mathf.Max(1, candidates.Count * 2);
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            Vector3 candidatePosition;
            if (candidates.Count > 0)
            {
                Transform point = candidates[Random.Range(0, candidates.Count)];
                Vector2 offset = Random.insideUnitCircle * pickupSpawnRandomRadius;
                candidatePosition = point.position + new Vector3(offset.x, 0f, offset.y);
            }
            else
            {
                Vector2 offset = Random.insideUnitCircle * pickupSpawnRandomRadius;
                candidatePosition = transform.position + new Vector3(offset.x, 0f, offset.y);
            }

            if (NavMesh.SamplePosition(
                    candidatePosition,
                    out NavMeshHit hit,
                    pickupSpawnNavMeshRadius,
                    filter))
            {
                spawnPosition = hit.position + Vector3.up * pickupSpawnHeight;
                return true;
            }
        }

        spawnPosition = default;
        return false;
    }

    private bool TryStartCriticalNeedsEnding()
    {
        // Hunger is stored as an adverse need, so compare its inverse (satiety) with the other care stats.
        int satiety = 100 - Stats.Hunger;
        if (_criticalNeedsEndingStarted ||
            Stats.Sleep >= criticalStatThreshold ||
            satiety >= criticalStatThreshold ||
            Stats.Love >= criticalStatThreshold ||
            Stats.Happiness >= criticalStatThreshold)
        {
            return false;
        }

        _criticalNeedsEndingStarted = true;

        if (GameStateMachine.Instance == null)
        {
            Debug.LogError($"{nameof(GameStateMachine)} is required to show the critical-needs ending.", this);
        }
        else
        {
            GameStateMachine.Instance.SetState(GameState.GameOver);
        }

        Time.timeScale = 0f;
        GameEvents.RaiseGameEnded(
            "The Worm Couldn't Go On",
            "Every need was neglected for too long. Your worm is gone."
        );
        return true;
    }

    private void ResolveSceneReferences()
    {
        List<Collider> indoorColliders = new List<Collider>();
        AddIndoorCollider(indoorColliders, "LivingRoomEnviromentColliders");
        AddIndoorCollider(indoorColliders, "KitchenEnviromentColliders");
        AddIndoorCollider(indoorColliders, "BathroomEnviromentColliders");
        AddIndoorCollider(indoorColliders, "DormEnviromentColliders");
        _indoorAreaColliders = indoorColliders.ToArray();

        if (kitchenPoint == null)
        {
            GameObject kitchen = GameObject.Find("KitchenPoint");
            if (kitchen == null)
            {
                kitchen = GameObject.Find("KitchenEnviromentColliders");
            }

            kitchenPoint = kitchen != null ? kitchen.transform : null;
        }

        if (frontDoor == null)
        {
            foreach (DoorInteraction door in FindObjectsByType<DoorInteraction>())
            {
                string doorName = door.name.ToLowerInvariant();
                if (doorName.Contains("front") || doorName.Contains("housedoor"))
                {
                    frontDoor = door;
                    break;
                }
            }
        }

        List<DoorInteraction> resolvedDoors = new List<DoorInteraction>();
        if (routeDoors != null)
        {
            foreach (DoorInteraction door in routeDoors)
            {
                if (door != null && !resolvedDoors.Contains(door))
                {
                    resolvedDoors.Add(door);
                }
            }
        }

        foreach (DoorInteraction door in FindObjectsByType<DoorInteraction>())
        {
            if (door != null && !resolvedDoors.Contains(door))
            {
                resolvedDoors.Add(door);
            }
        }

        if (frontDoor != null && resolvedDoors.Contains(frontDoor))
        {
            resolvedDoors.Remove(frontDoor);
            resolvedDoors.Insert(0, frontDoor);
        }
        routeDoors = resolvedDoors.ToArray();
    }

    private void MoveToRoamPoint()
    {
        if (_roamTarget == null ||
            Time.time >= _roamTargetExpiresAt ||
            Vector3.Distance(transform.position, _roamTarget.position) <= 1f)
        {
            Transform[] candidates = GetRoamPoints();
            if (candidates.Length == 0)
            {
                MoveToClosestModifierPickup();
                return;
            }

            _roamTarget = candidates[Random.Range(0, candidates.Length)];
            _roamTargetExpiresAt = Time.time + Mathf.Max(1f, roamTargetDuration);
        }

        TrySetDestination(_roamTarget.position);
    }

    private Transform[] GetRoamPoints()
    {
        List<Transform> points = new List<Transform>();
        AddValidPoints(points, indoorRoamPoints);
        AddValidPoints(points, outdoorRoamPoints);
        if (favouriteSpot != null && !points.Contains(favouriteSpot))
        {
            points.Add(favouriteSpot);
        }

        return points.ToArray();
    }

    private static void AddValidPoints(List<Transform> points, Transform[] candidates)
    {
        if (candidates == null)
        {
            return;
        }

        foreach (Transform candidate in candidates)
        {
            if (candidate != null && !points.Contains(candidate))
            {
                points.Add(candidate);
            }
        }
    }

    private void MoveTowards(Vector3 target)
    {
        TrySetDestination(target);
    }

    private void MoveToIndoorDestination(Vector3 target)
    {
        TrySetDestination(target, true);
    }

    private void UpdateSleepingState()
    {
        if (Stats.Sleep < sleepThreshold &&
            bed != null &&
            Vector3.Distance(transform.position, bed.position) <= GetNeedArrivalDistance())
        {
            if (_sleepCoroutine == null)
            {
                SetSleepingAnimation(true);
                _sleepCoroutine = StartCoroutine(RecoverSleep());
            }

            return;
        }

        StopSleeping();
    }

    private void UpdateEatingState()
    {
        if (Stats.Hunger >= hungerThreshold &&
            kitchenPoint != null &&
            Vector3.Distance(transform.position, kitchenPoint.position) <= GetNeedArrivalDistance())
        {
            if (_eatingCoroutine == null)
            {
                _eatingCoroutine = StartCoroutine(RecoverHunger());
            }

            return;
        }

        StopEating();
    }

    private IEnumerator RecoverSleep()
    {
        while (Stats.Sleep < sleepThreshold && IsAtBed())
        {
            yield return WaitForActiveTime(GetRecoveryInterval(sleepRecoveryStepsPerDay));

            if (GameStateMachine.Instance != null &&
                GameStateMachine.Instance.IsPlaying &&
                Stats.Sleep < sleepThreshold &&
                IsAtBed())
            {
                Stats.Modify(StatsType.Sleep, sleepRecoveryAmount);
            }
        }

        SetSleepingAnimation(false);
        _sleepCoroutine = null;
    }

    private IEnumerator RecoverHunger()
    {
        while (Stats.Hunger >= hungerThreshold && IsAtKitchen())
        {
            yield return WaitForActiveTime(GetRecoveryInterval(hungerRecoveryStepsPerDay));

            if (GameStateMachine.Instance != null &&
                GameStateMachine.Instance.IsPlaying &&
                Stats.Hunger >= hungerThreshold &&
                IsAtKitchen())
            {
                Stats.Modify(StatsType.Hunger, -hungerRecoveryAmount);
            }
        }

        _eatingCoroutine = null;
    }

    private IEnumerator WaitForActiveTime(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (GameStateMachine.Instance != null && GameStateMachine.Instance.IsPlaying)
            {
                elapsed += Time.deltaTime;
            }

            yield return null;
        }
    }

    private float GetRecoveryInterval(int stepsPerDay)
    {
        if (_dayCycle == null || _dayCycle.dayDuration <= 0f)
        {
            return 1f;
        }

        return _dayCycle.dayDuration / Mathf.Max(1, stepsPerDay);
    }

    private bool IsAtBed()
    {
        return bed != null &&
            Vector3.Distance(transform.position, bed.position) <= GetNeedArrivalDistance();
    }

    private bool IsAtKitchen()
    {
        return kitchenPoint != null &&
            Vector3.Distance(transform.position, kitchenPoint.position) <= GetNeedArrivalDistance();
    }

    private float GetNeedArrivalDistance()
    {
        return Mathf.Max(0.5f, _agent != null ? _agent.stoppingDistance + 0.35f : 0.5f);
    }

    private void StopSleeping()
    {
        if (_sleepCoroutine != null)
        {
            StopCoroutine(_sleepCoroutine);
            _sleepCoroutine = null;
        }

        SetSleepingAnimation(false);
    }

    private void SetSleepingAnimation(bool isSleeping)
    {
        if (_sleepAnimationActive == isSleeping)
        {
            return;
        }

        if (wormAnimator == null)
        {
            wormAnimator = GetComponentInChildren<Animator>(true);
        }

        if (wormAnimator == null || string.IsNullOrWhiteSpace(sleepingAnimationParameter))
        {
            return;
        }

        bool hasParameter = false;
        foreach (AnimatorControllerParameter parameter in wormAnimator.parameters)
        {
            if (parameter.name == sleepingAnimationParameter &&
                parameter.type == AnimatorControllerParameterType.Bool)
            {
                hasParameter = true;
                break;
            }
        }

        if (!hasParameter)
        {
            if (!_warnedMissingSleepAnimationParameter)
            {
                Debug.LogWarning(
                    $"Animator on {name} needs a Bool parameter named '{sleepingAnimationParameter}' to play the sleep animation.",
                    this
                );
                _warnedMissingSleepAnimationParameter = true;
            }

            return;
        }

        wormAnimator.SetBool(sleepingAnimationParameter, isSleeping);
        _sleepAnimationActive = isSleeping;
    }

    private void UpdateMoodMovementSpeed()
    {
        if (_agent == null || Stats == null || _baseAgentSpeed <= 0f)
        {
            return;
        }

        float speedMultiplier = 1f;
        if (Stats.Happiness < veryLowSocialThreshold)
        {
            speedMultiplier = sadSpeedMultiplier;
        }
        else if (Stats.Happiness >= approachSocialThreshold)
        {
            speedMultiplier = happySpeedMultiplier;
        }

        float targetSpeed = _baseAgentSpeed * speedMultiplier;
        _agent.speed = Mathf.MoveTowards(
            _agent.speed,
            targetSpeed,
            moodSpeedChangeRate * Time.deltaTime
        );
    }

    private void StopEating()
    {
        if (_eatingCoroutine != null)
        {
            StopCoroutine(_eatingCoroutine);
            _eatingCoroutine = null;
        }
    }

    private void MoveAwayFrom(Vector3 target)
    {
        Vector3 direction = transform.position - target;
        if (direction.sqrMagnitude > 0.001f)
        {
            TrySetDestination(transform.position + direction.normalized * distancerun * 2f);
        }
    }

    private void MoveToClosestModifierPickup()
    {
        GameObject closestPickup = null;
        float closestDistance = Mathf.Infinity;

        foreach (GameObject pickup in getModifierPickups)
        {
            if (pickup == null)
            {
                continue;
            }

            Pickup pickupComponent = pickup.GetComponent<Pickup>();
            if (pickupComponent == null || !pickupComponent.AllowAIAutoCollect)
            {
                continue;
            }

            float distance = Vector3.Distance(transform.position, pickup.transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestPickup = pickup;
            }
        }

        if (closestPickup != null)
        {
            TrySetDestination(closestPickup.transform.position);
        }
    }

    private void CollectNearbyModifierPickup()
    {
        foreach (GameObject pickupObject in getModifierPickups)
        {
            if (pickupObject == null)
            {
                continue;
            }

            Pickup pickup = pickupObject.GetComponent<Pickup>();
            if (pickup != null &&
                pickup.AllowAIAutoCollect &&
                Vector3.Distance(transform.position, pickupObject.transform.position) <= 1f)
            {
                pickup.TryCollect(this);
            }
        }
    }

    private bool TrySetDestination(Vector3 destination, bool mustStayIndoors = false)
    {
        if (_agent == null || !_agent.isActiveAndEnabled)
        {
            return false;
        }

        NavMeshQueryFilter queryFilter = new NavMeshQueryFilter
        {
            agentTypeID = _agent.agentTypeID,
            areaMask = _agent.areaMask
        };

        if (!_agent.isOnNavMesh)
        {
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit agentPosition, 5f, queryFilter) ||
                !_agent.Warp(agentPosition.position))
            {
                StopNavigationAndWarn("the worm is not on a valid NavMesh");
                return true;
            }
        }

        if (!NavMesh.SamplePosition(destination, out NavMeshHit destinationPosition, 5f, queryFilter))
        {
            StopNavigationAndWarn("the destination is not on a valid NavMesh");
            return true;
        }

        if (mustStayIndoors &&
            !IsInsideHouse(transform.position) &&
            frontDoor != null &&
            !frontDoor.IsOpen &&
            TryRouteToDoor(destinationPosition.position, true, queryFilter))
        {
            return true;
        }

        NavMeshPath targetPath = new NavMeshPath();
        if (NavMesh.CalculatePath(
                transform.position,
                destinationPosition.position,
                queryFilter,
                targetPath) &&
            targetPath.status == NavMeshPathStatus.PathComplete &&
                    (!mustStayIndoors ||
                     IsPathInsideHouse(targetPath) ||
                     (!IsInsideHouse(transform.position) && IsInsideHouse(destinationPosition.position))))
        {
            _doorToReach = null;
            _doorApproachPosition = default;
            _agent.isStopped = false;

            if (_agent.hasPath &&
                Vector3.Distance(_agent.destination, destinationPosition.position) < 0.1f)
            {
                return true;
            }

            if (_agent.SetPath(targetPath))
            {
                return true;
            }

            StopNavigationAndWarn("the NavMeshAgent could not apply the complete path");
            return true;
        }

        if (TryRouteToDoor(destinationPosition.position, mustStayIndoors, queryFilter))
        {
            return true;
        }

        _agent.isStopped = false;
        if (_agent.SetDestination(destinationPosition.position))
        {
            return true;
        }

        StopNavigationAndWarn("no valid NavMesh route was found");
        return true;
    }

    private DoorInteraction[] GetRouteDoors(bool crossingHouseBoundary)
    {
        if (routeDoors != null && routeDoors.Length > 0)
        {
            if (crossingHouseBoundary && frontDoor != null)
            {
                List<DoorInteraction> crossingDoors = new List<DoorInteraction>();
                crossingDoors.Add(frontDoor);
                foreach (DoorInteraction door in routeDoors)
                {
                    if (door != null && door != frontDoor)
                    {
                        crossingDoors.Add(door);
                    }
                }
                return crossingDoors.ToArray();
            }

            return routeDoors;
        }

        if (frontDoor != null)
        {
            return new[] { frontDoor };
        }

        return FindObjectsByType<DoorInteraction>();
    }

    private bool TryRouteToDoor(Vector3 destination, bool mustStayIndoors, NavMeshQueryFilter queryFilter)
    {
        DoorInteraction bestDoor = null;
        Vector3 bestApproachPosition = default;
        float bestPathLength = float.PositiveInfinity;
        bool crossingHouseBoundary = mustStayIndoors
            ? !IsInsideHouse(transform.position)
            : floorMeshRenderer != null && IsInsideHouse(transform.position) != IsInsideHouse(destination);
        DoorInteraction[] doors = GetRouteDoors(crossingHouseBoundary);

        foreach (DoorInteraction door in doors)
        {
            if (door == null || door.IsOpen || door.IsMoving ||
                !door.TryGetCenteredApproachPosition(transform.position, 0.8f, out Vector3 approachPosition))
            {
                continue;
            }

            if (!NavMesh.SamplePosition(approachPosition, out NavMeshHit approachHit, 1.5f, queryFilter))
            {
                continue;
            }

            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(
                    _agent.nextPosition,
                    approachHit.position,
                    queryFilter,
                    path) ||
                path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            if (mustStayIndoors &&
                !crossingHouseBoundary &&
                !IsInsideHouse(approachHit.position))
            {
                continue;
            }

            float pathLength = GetPathLength(path);
            float estimatedTotalLength = pathLength +
                Vector3.Distance(approachHit.position, destination);
            if (estimatedTotalLength < bestPathLength)
            {
                bestDoor = door;
                bestApproachPosition = approachHit.position;
                bestPathLength = estimatedTotalLength;
            }
        }

        if (bestDoor == null)
        {
            if (Time.time >= _doorRouteWarningExpiresAt)
            {
                Debug.LogWarning(
                    $"{name} cannot find a usable route to the front door for destination {destination}.",
                    this);
                _doorRouteWarningExpiresAt = Time.time + 2f;
            }
            return false;
        }

        if (_doorToReach != bestDoor)
        {
            Debug.Log($"{name} routing to the center of {bestDoor.name}.", this);
        }

        _doorToReach = bestDoor;
        _doorApproachPosition = bestApproachPosition;
        _agent.isStopped = false;

        if (_agent.hasPath &&
            Vector3.Distance(_agent.destination, bestApproachPosition) < 0.1f)
        {
            return true;
        }

        return _agent.SetDestination(bestApproachPosition);
    }

    private bool IsPathInsideHouse(NavMeshPath path)
    {
        if (_indoorAreaColliders == null || _indoorAreaColliders.Length == 0)
        {
            return true;
        }

        foreach (Vector3 corner in path.corners)
        {
            if (!IsInsideHouse(corner))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsInsideHouse(Vector3 position)
    {
        if (_indoorAreaColliders != null && _indoorAreaColliders.Length > 0)
        {
            foreach (Collider collider in _indoorAreaColliders)
            {
                if (collider.bounds.Contains(position))
                {
                    return true;
                }
            }

            return false;
        }

        return floorMeshRenderer != null && floorMeshRenderer.bounds.Contains(position);
    }

    private static float GetPathLength(NavMeshPath path)
    {
        float length = 0f;
        for (int i = 1; i < path.corners.Length; i++)
        {
            length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        }

        return length;
    }

    private bool TryOpenNearbyDoor()
    {
        if (_doorBeingOpened != null)
        {
            if (_doorBeingOpened.IsMoving)
            {
                _agent.isStopped = true;
                return true;
            }

            _doorBeingOpened = null;
            _doorToReach = null;
            _doorApproachPosition = default;
            _agent.isStopped = false;
            _agent.ResetPath();
            return false;
        }

        if (_doorToReach != null &&
            !_doorToReach.IsOpen &&
            !_doorToReach.IsMoving &&
            !IsCenteredAtDoor(_doorToReach))
        {
            return false;
        }

        const float doorDetectionRadius = 1.5f;
        Collider[] nearbyColliders = Physics.OverlapSphere(
            transform.position,
            doorDetectionRadius,
            Physics.AllLayers,
            QueryTriggerInteraction.Collide);

        DoorInteraction nearestDoor = null;
        float nearestDistance = float.PositiveInfinity;

        if (_doorToReach != null &&
            !_doorToReach.IsOpen &&
            !_doorToReach.IsMoving &&
            IsCenteredAtDoor(_doorToReach))
        {
            nearestDoor = _doorToReach;
        }

        foreach (Collider nearbyCollider in nearbyColliders)
        {
            DoorInteraction door = nearbyCollider.GetComponentInParent<DoorInteraction>();
            if (door == null || (door.IsOpen && !door.IsMoving))
            {
                continue;
            }

            if (nearestDoor != null && door != nearestDoor)
            {
                continue;
            }

            float distance = Vector3.Distance(transform.position, nearbyCollider.ClosestPoint(transform.position));
            if (distance < nearestDistance)
            {
                nearestDoor = door;
                nearestDistance = distance;
            }
        }

        if (nearestDoor != null)
        {
            _doorBeingOpened = nearestDoor;
            nearestDoor.Interact(gameObject);
            _agent.isStopped = true;
            _agent.ResetPath();
            return true;
        }

        return false;
    }

    private bool IsDoorNearby(DoorInteraction door, float radius)
    {
        Collider doorCollider = door.GetComponentInChildren<Collider>();
        return doorCollider != null &&
            Vector3.Distance(transform.position, doorCollider.ClosestPoint(transform.position)) <= radius;
    }

    private bool IsCenteredAtDoor(DoorInteraction door)
    {
        if (door == null)
        {
            return false;
        }

        Vector3 currentFlat = transform.position;
        Vector3 targetFlat = _doorApproachPosition;
        currentFlat.y = 0f;
        targetFlat.y = 0f;

        return Vector3.Distance(currentFlat, targetFlat) <= 0.5f &&
            (!_agent.hasPath || _agent.remainingDistance <= 0.6f);
    }

    private void StopNavigationAndWarn(string reason)
    {
        if (_agent != null)
        {
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        if (Time.time >= _navigationWarningExpiresAt)
        {
            Debug.LogWarning($"{name}: stopped navigation because {reason}.", this);
            _navigationWarningExpiresAt = Time.time + 2f;
        }
    }

}