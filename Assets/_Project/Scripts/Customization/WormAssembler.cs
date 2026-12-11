using UnityEngine;

public class WormAssembler : MonoBehaviour
{
    [Header("Sockets")]
    public Transform hatSocket;
    public Transform eyewearSocket;

    [Header("Available Items")]
    public AccessoryData[] availableHats;
    public AccessoryData[] availableEyewear;

    private void Awake()
    {
        CustomizationData.availableHats = availableHats;
        CustomizationData.availableEyewear = availableEyewear;
    }

    void Start()
    {
        ApplySavedCustomization();
    }

    public void ApplySavedCustomization()
    {
        ApplyPendingOutfitEffects();
        ClearSocket(hatSocket);
        ClearSocket(eyewearSocket);

        int hatIdx = CustomizationData.selectedHatIndex;
        if (hatIdx >= 0
            && CustomizationData.availableHats != null
            && hatIdx < CustomizationData.availableHats.Length)
        {
            AccessoryData hatData = CustomizationData.availableHats[hatIdx];
            if (hatData != null && hatData.prefab != null)
            {
                GameObject hat = Instantiate(hatData.prefab, hatSocket);
                hat.transform.localPosition = Vector3.zero;
                hat.transform.localRotation = Quaternion.identity;
            }
        }

        int eyeIdx = CustomizationData.selectedEyewearIndex;
        if (eyeIdx >= 0
            && CustomizationData.availableEyewear != null
            && eyeIdx < CustomizationData.availableEyewear.Length)
        {
            AccessoryData eyeData = CustomizationData.availableEyewear[eyeIdx];
            if (eyeData != null && eyeData.prefab != null)
            {
                GameObject eye = Instantiate(eyeData.prefab, eyewearSocket);
                eye.transform.localPosition = Vector3.zero;
                eye.transform.localRotation = Quaternion.identity;
            }
        }
    }

    private void ApplyPendingOutfitEffects()
    {
        if (CustomizationData.hasConfirmedOutfit ||
            (CustomizationData.selectedHatIndex < 0 && CustomizationData.selectedEyewearIndex < 0))
        {
            return;
        }

        WormAI worm = GetComponent<WormAI>();
        if (worm == null || worm.Stats == null)
        {
            Debug.LogWarning("Cannot apply pending accessory preferences because this assembler has no worm stats.", this);
            return;
        }

        int happinessEffect = CustomizationData.GetHappinessEffect(
            CustomizationData.availableHats,
            CustomizationData.selectedHatIndex,
            CustomizationData.availableEyewear,
            CustomizationData.selectedEyewearIndex);
        int loveEffect = CustomizationData.GetLoveEffect(
            CustomizationData.availableHats,
            CustomizationData.selectedHatIndex,
            CustomizationData.availableEyewear,
            CustomizationData.selectedEyewearIndex);

        worm.Stats.Modify(StatsType.Happiness, happinessEffect);
        worm.Stats.Modify(StatsType.Love, loveEffect);
        CustomizationData.appliedHappinessEffect = happinessEffect;
        CustomizationData.appliedLoveEffect = loveEffect;
        CustomizationData.hasConfirmedOutfit = true;
    }

    private void ClearSocket(Transform socket)
    {
        if (socket == null) return;
        for (int i = socket.childCount - 1; i >= 0; i--)
        {
            Transform child = socket.GetChild(i);
            child.SetParent(null);    
            Destroy(child.gameObject); 
        }
    }
}