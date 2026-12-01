using System.Collections.Generic;
using UnityEngine;

public class HenSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject henPrefab;
    [SerializeField] private WormAI worm;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private Transform fleePoint;

    [Header("Settings")]
    [SerializeField] private float spawnChance = 0.5f;
    [SerializeField] private int minHensPerDay = 1;
    [SerializeField] private int maxHensPerDay = 3;
    [SerializeField] private int maxActiveHens = 6;

    private readonly List<GameObject> activeHens = new List<GameObject>();

    private void OnEnable() => GameEvents.OnDayStarted += HandleDayStarted;
    private void OnDisable() => GameEvents.OnDayStarted -= HandleDayStarted;

    private void HandleDayStarted(int day)
    {
        if (worm == null || henPrefab == null || spawnPoints == null || spawnPoints.Length == 0)
            return;

        if (Random.value > spawnChance)
            return;

        activeHens.RemoveAll(hen => hen == null);

        int toSpawn = Random.Range(minHensPerDay, maxHensPerDay + 1);
        toSpawn = Mathf.Min(toSpawn, maxActiveHens - activeHens.Count);

        for (int i = 0; i < toSpawn; i++)
        {
            Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];
            GameObject hen = Instantiate(henPrefab, point.position, point.rotation);

            var henNPC = hen.GetComponent<HenNPC>();
            if (henNPC != null)
            {
                Transform fleeDestination = fleePoint != null ? fleePoint : point;
                henNPC.Setup(worm, fleeDestination);
            }

            activeHens.Add(hen);
        }
    }
}