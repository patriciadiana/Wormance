using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SwitchToCustomization : MonoBehaviour, IInteractable
{
    public static SwitchToCustomization Instance { get; private set; }

    [Header("Scene Settings")]
    public string customizationSceneName = "CustomizeWorm";

    [Header("Camera Reference")]
    public Camera playerCamera;

    private bool isCustomizing = false;
    private List<Canvas> mainCanvases = new List<Canvas>();

    private void Awake()
    {
        Instance = this;
    }

    public string GetPrompt()
    {
        if (isCustomizing) return "";
        return "Customize Worm";
    }

    public void Interact(GameObject interactor)
    {
        if (isCustomizing) return;

        // The scene has multiple stations; finish the one that actually opened customization.
        Instance = this;

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
            if (playerCamera == null)
            {
                Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
                foreach (var cam in allCameras)
                {
                    if (cam.gameObject.scene.name != customizationSceneName)
                    {
                        playerCamera = cam;
                        break;
                    }
                }
            }
        }

        mainCanvases.Clear();
        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
        foreach (var canvas in allCanvases)
        {
            if (canvas.gameObject.scene.name != customizationSceneName)
            {
                mainCanvases.Add(canvas);
            }
        }

        StartCoroutine(LoadCustomization());
    }

    private IEnumerator LoadCustomization()
    {
        isCustomizing = true;

        if (GameStateMachine.Instance != null)
            GameStateMachine.Instance.SetState(GameState.Paused);

        if (playerCamera != null)
            playerCamera.gameObject.SetActive(false);

        foreach (var canvas in mainCanvases)
        {
            if (canvas != null) canvas.enabled = false;
        }

        yield return SceneManager.LoadSceneAsync(customizationSceneName, LoadSceneMode.Additive);

        Scene customScene = SceneManager.GetSceneByName(customizationSceneName);
        foreach (GameObject rootObj in customScene.GetRootGameObjects())
        {
            if (rootObj.GetComponentInChildren<AudioListener>() != null)
                rootObj.GetComponentInChildren<AudioListener>().enabled = false;
        }
    }

    public void FinishCustomization()
    {
        StartCoroutine(UnloadCustomization());
    }

    private IEnumerator UnloadCustomization()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
            if (playerCamera == null)
            {
                Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
                foreach (var cam in allCameras)
                {
                    if (cam.gameObject.scene.name != customizationSceneName)
                    {
                        playerCamera = cam;
                        break;
                    }
                }
            }
        }
        if (playerCamera != null)
            playerCamera.gameObject.SetActive(true);

        if (mainCanvases.Count == 0)
        {
            Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
            foreach (var canvas in allCanvases)
            {
                if (canvas.gameObject.scene.name != customizationSceneName)
                {
                    mainCanvases.Add(canvas);
                }
            }
        }

        foreach (var canvas in mainCanvases)
        {
            if (canvas != null)
            {
                canvas.gameObject.SetActive(true);
                canvas.enabled = true;
            }
        }

        yield return SceneManager.UnloadSceneAsync(customizationSceneName);

        WormAssembler wormAssembler = FindAnyObjectByType<WormAssembler>();
        if (wormAssembler != null)
        {
            wormAssembler.ApplySavedCustomization();
        }

        if (GameStateMachine.Instance != null)
            GameStateMachine.Instance.SetState(GameState.Playing);

        isCustomizing = false;
    }
}