using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(WormAI))]
[RequireComponent(typeof(NavMeshAgent))]
public class WormSave : MonoBehaviour, ISaveable
{
    private WormAI wormAI;
    private NavMeshAgent agent;

    private void Awake()
    {
        wormAI = GetComponent<WormAI>();
        agent = GetComponent<NavMeshAgent>();
    }

    public void SaveData(GameSaveData saveData)
    {
        if (saveData.wormData == null)
            saveData.wormData = new WormSaveData();

        saveData.wormData.wormPosition = transform.position;

        if (wormAI != null && wormAI.Stats != null)
        {
            saveData.wormData.sleep = wormAI.Stats.Sleep;
            saveData.wormData.hunger = wormAI.Stats.Hunger;
            saveData.wormData.love = wormAI.Stats.Love;
            saveData.wormData.happiness = wormAI.Stats.Happiness;
        }
    }

    public void LoadData(GameSaveData saveData)
    {
        if (saveData.wormData == null) return;

        if (agent != null && agent.isOnNavMesh)
            agent.Warp(saveData.wormData.wormPosition);
        else
            transform.position = saveData.wormData.wormPosition;

        if (wormAI != null && wormAI.Stats != null)
        {
            wormAI.Stats.SetRawStats(
                saveData.wormData.sleep,
                saveData.wormData.hunger,
                saveData.wormData.love,
                saveData.wormData.happiness
            );
        }
    }
}