using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class GameSaveData
{
    public string currentScene;
    public PlayerSaveData playerData = new PlayerSaveData();
    public WormSaveData wormData = new WormSaveData();

    public DaySaveData dayData = new DaySaveData();

    // NPC schedules
    public List<NPCScheduledDay> npcSchedule =
        new List<NPCScheduledDay>();

    // NPC suspicions (per npcId)
    public List<SuspicionSaveData> suspicionData = new List<SuspicionSaveData>();
}

[System.Serializable]
public class PlayerSaveData
{
    public Vector3 playerPosition;
}

[System.Serializable]
public class WormSaveData
{
    public Vector3 wormPosition;
    public int sleep;
    public int hunger;
    public int love;
    public int happiness;
    public bool hasConfirmedOutfit;
    public int selectedHatIndex = -1;
    public int selectedEyewearIndex = -1;
    public int appliedHappinessEffect;
    public int appliedLoveEffect;
}

[System.Serializable]
public class DaySaveData
{
    public int currentDay;
    public float dayTimer;
    public bool isRunning;
}

[System.Serializable]
public class SuspicionSaveData
{
    public string npcId;
    public float level;
}