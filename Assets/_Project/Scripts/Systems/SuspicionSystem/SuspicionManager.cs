using System;
using System.Collections.Generic;
using UnityEngine;

public class SuspicionManager : Singleton<SuspicionManager>, ISaveable
{
    public const float Min = 0f;
    public const float Max = 100f;

    private Dictionary<string, float> suspicions = new Dictionary<string, float>();
    public static event Action<string, float> OnSuspicionChanged;

    public float GetSuspicionLevel(string npcId)
    {
        if (suspicions.TryGetValue(npcId, out float value))
            return value;

        return 0f;
    }

    public void ModifySuspicion(string npcId, float delta)
    {
        float current = GetSuspicionLevel(npcId);
        float clamped = Mathf.Clamp(current + delta, Min, Max);

        if (Mathf.Approximately(clamped, current)) return;

        suspicions[npcId] = clamped;
        OnSuspicionChanged?.Invoke(npcId, clamped);
    }

    public void ResetSuspicion(string npcId)
    {
        suspicions[npcId] = 0f;
        OnSuspicionChanged?.Invoke(npcId, 0f);
    }

    public List<KeyValuePair<string, float>> GetNonZeroSuspicions()
    {
        var result = new List<KeyValuePair<string, float>>();
        foreach (var kvp in suspicions)
        {
            if (kvp.Value > 0f)
                result.Add(kvp);
        }
        result.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        return result;
    }

    public void SaveData(GameSaveData saveData)
    {
        saveData.suspicionData = new List<SuspicionSaveData>();

        foreach (var kvp in suspicions)
        {
            if (kvp.Value <= 0f) continue;
            saveData.suspicionData.Add(new SuspicionSaveData
            {
                npcId = kvp.Key,
                level = kvp.Value
            });
        }
    }

    public void LoadData(GameSaveData saveData)
    {
        suspicions.Clear();

        if (saveData?.suspicionData != null)
        {
            foreach (var entry in saveData.suspicionData)
            {
                if (string.IsNullOrEmpty(entry.npcId)) continue;
                suspicions[entry.npcId] = Mathf.Clamp(entry.level, Min, Max);
            }
        }

        foreach (var kvp in suspicions)
            OnSuspicionChanged?.Invoke(kvp.Key, kvp.Value);
    }
}
