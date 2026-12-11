using UnityEngine;

public enum WormAccessoryAffinity
{
    Neutral,
    Likes,
    Dislikes
}

[CreateAssetMenu(fileName = "NewAccessory", menuName = "Wormance/Accessory")]
public class AccessoryData : ScriptableObject
{
    public string accessoryName;
    public GameObject prefab;

    [Header("Worm preference")]
    public WormAccessoryAffinity wormAffinity;
    [Min(0)] public int happinessEffect = 10;
    [Min(0)] public int loveEffect = 5;

    public int HappinessEffect => GetSignedEffect(happinessEffect);
    public int LoveEffect => GetSignedEffect(loveEffect);

    private int GetSignedEffect(int magnitude)
    {
        return wormAffinity switch
        {
            WormAccessoryAffinity.Likes => magnitude,
            WormAccessoryAffinity.Dislikes => -magnitude,
            _ => 0
        };
    }
}