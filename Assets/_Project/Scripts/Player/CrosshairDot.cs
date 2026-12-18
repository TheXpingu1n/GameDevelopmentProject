using UnityEngine;

public class CrosshairDot : MonoBehaviour
{
    [SerializeField] private float dotSize = 6f;
    [SerializeField] private Color dotColor = Color.white;

    private Texture2D dotTexture;

    private void Awake()
    {
        dotTexture = new Texture2D(1, 1);
        dotTexture.SetPixel(0, 0, dotColor);
        dotTexture.Apply();
    }

    private void OnGUI()
    {
        if (PauseMenu.IsPaused) return;

        float x = (Screen.width - dotSize) * 0.5f;
        float y = (Screen.height - dotSize) * 0.5f;
        GUI.DrawTexture(new Rect(x, y, dotSize, dotSize), dotTexture);
    }
}