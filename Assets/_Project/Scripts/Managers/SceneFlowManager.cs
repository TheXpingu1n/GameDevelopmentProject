using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneFlowManager : MonoBehaviour
{
    [Header("Scene Names")]
    [SerializeField] private string mainMenuScene = "MainMenu";
    [SerializeField] private string controlsScene = "ControlsMenu";
    [SerializeField] private string gameplayScene = "MainGameplay";
    [SerializeField] private string winScene = "WinMenu";
    [SerializeField] private string loseScene = "LoseMenu";

    [Header("Menu Behavior")]
    [SerializeField] private bool unlockCursorOnStart = true;
    [SerializeField] private float endGameDelay = 2f;

    [Header("Optional Gameplay Check")]
    [SerializeField] private SteleController stele;

    private float menuOpenTime;
    private bool gameEnded;

    private void Awake()
    {
        menuOpenTime = Time.unscaledTime;

        if (unlockCursorOnStart)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private bool CanClickMenuButton() => Time.unscaledTime - menuOpenTime >= 0.35f;

    public void LoadMainMenu() { if (CanClickMenuButton()) LoadSingle(mainMenuScene); }
    public void LoadControls() { if (CanClickMenuButton()) LoadSingle(controlsScene); }
    public void LoadGameplay() { if (CanClickMenuButton()) LoadSingle(gameplayScene); }
    public void LoadWin() => EndGame(winScene);

    public void LoadLose() => EndGame(loseScene);

    // Hook PlayerController.onOutOfStrikes here so winning on the 9th strike doesn't count as a loss
    public void LoadLoseIfNotCompleted()
    {
        if (stele != null && stele.isCompleted) return;
        EndGame(loseScene);
    }

    public void QuitGame()
    {
        if (!CanClickMenuButton()) return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void EndGame(string targetScene)
    {
        if (gameEnded) return;
        gameEnded = true;
        StartCoroutine(LoadAfterDelay(targetScene));
    }

    private IEnumerator LoadAfterDelay(string targetScene)
    {
        yield return new WaitForSecondsRealtime(endGameDelay);
        LoadSingle(targetScene);
    }

    private static void LoadSingle(string sceneName)
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }
}