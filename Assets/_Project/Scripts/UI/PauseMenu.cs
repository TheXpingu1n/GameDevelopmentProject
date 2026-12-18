using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PauseMenu : MonoBehaviour
{
    [Tooltip("Scene loaded by the Leave button.")]
    [SerializeField] private string homeSceneName = "MainMenu";
    [SerializeField] private bool escapeToggles = true;

    public static bool IsPaused { get; private set; }

    private GameObject pauseButton;
    private GameObject menuRoot;
    private float timeScaleBeforePause = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsPaused = false;
    }

    private void Awake()
    {
        UIFactory.EnsureEventSystem();
        BuildUI();
        SetMenuVisible(false);
    }

    private void Update()
    {
        if (!escapeToggles || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
            return;

        if (IsPaused)
            Continue();
        else
            Pause();
    }

    public void Pause()
    {
        if (IsPaused)
            return;

        timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        IsPaused = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetMenuVisible(true);
    }

    public void Continue()
    {
        if (!IsPaused)
            return;

        Time.timeScale = timeScaleBeforePause;
        AudioListener.pause = false;
        IsPaused = false;

        SetMenuVisible(false);
    }

    public void Restart()
    {
        ResetTime();

        Scene root = SceneManager.GetSceneAt(0);
        if (root.buildIndex >= 0)
            SceneManager.LoadScene(root.buildIndex, LoadSceneMode.Single);
        else
            SceneManager.LoadScene(root.name, LoadSceneMode.Single);
    }

    public void Leave()
    {
        ResetTime();
        SceneManager.LoadScene(homeSceneName, LoadSceneMode.Single);
    }

    private static void ResetTime()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        IsPaused = false;
    }

    private void OnDestroy()
    {
        if (IsPaused)
            ResetTime();
    }

    private void SetMenuVisible(bool visible)
    {
        if (menuRoot != null)
            menuRoot.SetActive(visible);
        if (pauseButton != null)
            pauseButton.SetActive(!visible);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void BuildUI()
    {
        Canvas canvas = UIFactory.CreateCanvas("PauseCanvas", 100, transform);

        var button = UIFactory.CreateButton("PauseButton", canvas.transform, "II", new Vector2(90f, 90f), 44f, Pause);
        var buttonRt = (RectTransform)button.transform;
        buttonRt.anchorMin = buttonRt.anchorMax = new Vector2(1f, 1f);
        buttonRt.pivot = new Vector2(1f, 1f);
        buttonRt.anchoredPosition = new Vector2(-30f, -30f);
        pauseButton = button.gameObject;

        RectTransform overlay = UIFactory.CreatePanel("PauseOverlay", canvas.transform, new Color(0f, 0f, 0f, 0.6f));
        UIFactory.Stretch(overlay);
        menuRoot = overlay.gameObject;

        RectTransform box = UIFactory.CreatePanel("MenuBox", overlay, UIFactory.PanelColor);
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
        box.sizeDelta = new Vector2(560f, 540f);
        UIFactory.AddVerticalLayout(box.gameObject, 24f, 40);

        TextMeshProUGUI title = UIFactory.CreateText("Title", box, "Paused", 64f, FontStyles.Bold);
        UIFactory.SetPreferredSize(title.gameObject, new Vector2(480f, 100f));

        var buttonSize = new Vector2(420f, 84f);
        UIFactory.CreateButton("ContinueButton", box, "Continue", buttonSize, 38f, Continue);
        UIFactory.CreateButton("RestartButton", box, "Restart", buttonSize, 38f, Restart);
        UIFactory.CreateButton("LeaveButton", box, "Leave", buttonSize, 38f, Leave);
    }
}
