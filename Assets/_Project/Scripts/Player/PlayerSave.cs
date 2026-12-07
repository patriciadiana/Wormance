using UnityEngine;
using UnityEngine.InputSystem.XR;

public class PlayerSave : MonoBehaviour, ISaveable
{
    private CharacterController characterController;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    public void LoadData(GameSaveData saveData)
    {
        if (characterController != null)
        {
            characterController.enabled = false;
            transform.position = saveData.playerData.playerPosition;
            characterController.enabled = true;
        }
    }

    public void SaveData(GameSaveData saveData)
    {
        saveData.playerData.playerPosition = transform.position;
    }
}
