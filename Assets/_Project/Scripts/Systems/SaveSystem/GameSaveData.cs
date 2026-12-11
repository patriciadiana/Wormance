using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class GameSaveData
{
    public string currentScene;
    public PlayerSaveData playerData = new PlayerSaveData();
    public WormSaveData wormData = new WormSaveData();
    // NPC schedules
    public List<NPCScheduledDay> npcSchedule =
        new List<NPCScheduledDay>();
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