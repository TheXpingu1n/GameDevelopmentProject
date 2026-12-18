using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;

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
    [SerializeField] private PlayerController player;
    [SerializeField] private DayNightCycle dayNight;

    [Header("Score Settings")]
    [SerializeField] private float timeMultiplier = 2f;
    [SerializeField] private float strikeMultiplier = 50f;
    [SerializeField] private float oilMultiplier = 3f;
    [SerializeField] private TMP_Text scoreText;

    public static int LastScore { get; private set; }
    public static string LastScoreBreakdown { get; private set; }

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

        if (scoreText != null)
            scoreText.text = LastScoreBreakdown;
    }

    private void Update()
    {
        if (gameEnded || player == null || dayNight == null)
            return;

        if (stele != null && stele.isCompleted)
            return;

        if (dayNight.IsNight && player.LampOil <= 0f)
            EndGame(loseScene);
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
        CalculateAndSaveScore();
        StartCoroutine(LoadAfterDelay(targetScene));
    }

    private void CalculateAndSaveScore()
    {
        int timeLeft = dayNight != null ? Mathf.CeilToInt(dayNight.RemainingSeconds) : 0;
        int strikesLeft = player != null ? player.RemainingStrikes : 0;
        int oilLeft = player != null ? Mathf.CeilToInt(player.LampOil) : 0;

        int timePts = Mathf.RoundToInt(timeLeft * timeMultiplier);
        int strikePts = Mathf.RoundToInt(strikesLeft * strikeMultiplier);
        int oilPts = Mathf.RoundToInt(oilLeft * oilMultiplier);

        LastScore = timePts + strikePts + oilPts;
        LastScoreBreakdown = $"Score: {LastScore}";
        //LastScoreBreakdown = $"Score: {LastScore}\nTime ({timeLeft}s x {timeMultiplier}) + Strikes ({strikesLeft} x {strikeMultiplier}) + Oil ({oilLeft}% x {oilMultiplier})";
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