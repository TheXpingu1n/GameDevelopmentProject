using UnityEngine;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using static UnityEngine.UI.Image;

public class OnControlsButtonPress : MonoBehaviour
{
    public void switchScene() {
        SceneManager.LoadScene("ControlsMenu");
    }
}
