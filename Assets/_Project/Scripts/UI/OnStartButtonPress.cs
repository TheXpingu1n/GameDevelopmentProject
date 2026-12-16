using UnityEngine;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using static UnityEngine.UI.Image;

public class OnStartButtonPress : MonoBehaviour
{
    public void startGame() {
        SceneManager.LoadScene("PlaceHolderSceneName");
    }
}
