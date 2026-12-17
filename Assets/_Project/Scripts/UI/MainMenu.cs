using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "Sandbox_stele";
    [SerializeField] private string gameTitle = "Runic Strike";

    private void Awake()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        UIFactory.EnsureEventSystem();
        BuildUI();
    }

    public void Play()
    {
        SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void BuildUI()
    {
        Canvas canvas = UIFactory.CreateCanvas("MainMenuCanvas", 0, transform);

        RectTransform background = UIFactory.CreatePanel("Background", canvas.transform, new Color(0.06f, 0.05f, 0.045f, 1f));
        UIFactory.Stretch(background);

        RectTransform column = UIFactory.CreatePanel("Column", background, new Color(0f, 0f, 0f, 0f));
        column.anchorMin = column.anchorMax = new Vector2(0.5f, 0.5f);
        column.sizeDelta = new Vector2(800f, 640f);
        UIFactory.AddVerticalLayout(column.gameObject, 28f, 20);

        TextMeshProUGUI title = UIFactory.CreateText("Title", column, gameTitle, 110f, FontStyles.Bold);
        UIFactory.SetPreferredSize(title.gameObject, new Vector2(800f, 180f));

        var buttonSize = new Vector2(420f, 90f);
        UIFactory.CreateButton("PlayButton", column, "Play", buttonSize, 42f, Play);
        UIFactory.CreateButton("QuitButton", column, "Quit", buttonSize, 42f, Quit);
    }
}
