using UnityEngine;

public class CustomizationData : MonoBehaviour
{
    public static int selectedHatIndex = -1;
    public static int selectedEyewearIndex = -1;

    public static AccessoryData[] availableHats;
    public static AccessoryData[] availableEyewear;
    public static bool hasConfirmedOutfit;
    public static int appliedHappinessEffect;
    public static int appliedLoveEffect;

    public static int GetHappinessEffect(
        AccessoryData[] hats,
        int hatIndex,
        AccessoryData[] eyewear,
        int eyewearIndex)
    {
        return (GetAccessory(hats, hatIndex)?.HappinessEffect ?? 0)
            + (GetAccessory(eyewear, eyewearIndex)?.HappinessEffect ?? 0);
    }

    public static int GetLoveEffect(
        AccessoryData[] hats,
        int hatIndex,
        AccessoryData[] eyewear,
        int eyewearIndex)
    {
        return (GetAccessory(hats, hatIndex)?.LoveEffect ?? 0)
            + (GetAccessory(eyewear, eyewearIndex)?.LoveEffect ?? 0);
    }

    private static AccessoryData GetAccessory(AccessoryData[] accessories, int index)
    {
        return accessories != null && index >= 0 && index < accessories.Length
            ? accessories[index]
            : null;
    }
}
