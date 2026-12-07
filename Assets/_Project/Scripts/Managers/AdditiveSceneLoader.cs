using UnityEngine;
using UnityEngine.SceneManagement;

public class AdditiveSceneLoader : MonoBehaviour
{
    [SerializeField] private string environmentScene = "Main_Environment";
    [SerializeField] private string[] otherScenes = { "Main_Gameplay", "Main_UI" };

    private void Awake()
    {
        LoadIfNeeded(environmentScene);
        foreach (string sceneName in otherScenes)
        {
            LoadIfNeeded(sceneName);
        }

        Scene env = SceneManager.GetSceneByName(environmentScene);
        if (env.IsValid() && env.isLoaded)
        {
            SceneManager.SetActiveScene(env);
        }
    }

    private void LoadIfNeeded(string sceneName)
    {
        if (!SceneManager.GetSceneByName(sceneName).isLoaded)
        {
            SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
        }
    }
}
