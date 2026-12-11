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
        saveData.wormData.hasConfirmedOutfit = CustomizationData.hasConfirmedOutfit;
        saveData.wormData.selectedHatIndex = CustomizationData.selectedHatIndex;
        saveData.wormData.selectedEyewearIndex = CustomizationData.selectedEyewearIndex;
        saveData.wormData.appliedHappinessEffect = CustomizationData.appliedHappinessEffect;
        saveData.wormData.appliedLoveEffect = CustomizationData.appliedLoveEffect;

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

        CustomizationData.hasConfirmedOutfit = saveData.wormData.hasConfirmedOutfit;
        CustomizationData.selectedHatIndex = CustomizationData.hasConfirmedOutfit
            ? saveData.wormData.selectedHatIndex
            : -1;
        CustomizationData.selectedEyewearIndex = CustomizationData.hasConfirmedOutfit
            ? saveData.wormData.selectedEyewearIndex
            : -1;
        CustomizationData.appliedHappinessEffect = saveData.wormData.appliedHappinessEffect;
        CustomizationData.appliedLoveEffect = saveData.wormData.appliedLoveEffect;

        if (agent != null && agent.isOnNavMesh)
            agent.Warp(saveData.wormData.wormPosition);
        else
            transform.position = saveData.wormData.wormPosition;

        WormAssembler assembler = FindAnyObjectByType<WormAssembler>();
        if (assembler != null)
        {
            assembler.ApplySavedCustomization();
        }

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