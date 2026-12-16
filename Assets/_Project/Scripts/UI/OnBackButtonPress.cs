using UnityEngine;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using static UnityEngine.UI.Image;

public class OnBackButtonPress : MonoBehaviour
{
    public void switchBack() {
        SceneManager.LoadScene("StartMenu");
    }
}
