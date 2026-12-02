using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [Header("Pop-Ups")]
    [SerializeField] private GameObject settingsUI;
    [SerializeField] private GameObject creditsUI;
    [SerializeField] private GameObject disclaimerUI;

    [Header("Start Game")]
    [SerializeField] private string gameSceneName = "MainScene - kerb";
    [Tooltip("Play the cloud transition before loading the game. Needs a TransitionScript in this scene.")]
    [SerializeField] private bool useCloudTransition = true;
    [Tooltip("The cloud transition in this scene. Can be turned off in the Hierarchy; it's turned on when needed. Leave empty to find it automatically.")]
    [SerializeField] private TransitionScript cloudTransition;

    public void ShowDisclaimer()
    {
        disclaimerUI.SetActive(true);
    }

    public void HideDisclaimer()
    {
        disclaimerUI.SetActive(false);
    }

    public void StartGame()
    {
        if (useCloudTransition)
        {
            TransitionScript transition = GetTransition();
            if (transition != null)
            {
                // Clouds close -> game scene loads under them -> clouds open in the game scene
                transition.TransitionToScene(gameSceneName);
                return;
            }
        }

        if (useCloudTransition)
            Debug.LogWarning("MainMenuManager: no TransitionScript in the menu scene, loading without clouds.", this);

        SceneManager.LoadScene(gameSceneName);
    }

    /// Finds the transition (even if it's turned off) and turns it and its parents on.
    TransitionScript GetTransition()
    {
        if (cloudTransition == null)
            cloudTransition = TransitionScript.Instance != null
                ? TransitionScript.Instance
                : FindAnyObjectByType<TransitionScript>(FindObjectsInactive.Include);

        if (cloudTransition == null) return null;

        TransitionScript.ActivateWithParents(cloudTransition.transform);
        return cloudTransition;
    }

    /// Closes the game (does nothing in the Unity Editor).
    public void ExitGame()
    {
        Debug.Log("MainMenuManager: exiting the game.", this);
        Application.Quit();
    }

    public void RetryGame()
    {
        string current = SceneManager.GetActiveScene().name;
        Time.timeScale = 1f;   // in case the game was paused

        // Clouds close -> same scene reloads -> clouds open
        TransitionScript transition = GetTransition();
        if (useCloudTransition && transition != null)
        {
            transition.TransitionToScene(current);
            return;
        }

        SceneManager.LoadScene(current);
    }

    public void ShowSettings()
    {
        settingsUI.SetActive(true);
    }

    public void HideSettings()
    {
        settingsUI.SetActive(false);
    }

    public void ShowCredits()
    {
        creditsUI.SetActive(true);
    }

    public void HideCredits()
    {
        creditsUI.SetActive(false);
    }
}