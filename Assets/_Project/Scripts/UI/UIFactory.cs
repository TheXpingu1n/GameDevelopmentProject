using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class UIFactory
{
    public static readonly Color ButtonColor = new Color(0.20f, 0.16f, 0.12f, 0.95f);
    public static readonly Color ButtonHighlight = new Color(0.36f, 0.27f, 0.18f, 1f);
    public static readonly Color ButtonPressed = new Color(0.50f, 0.36f, 0.20f, 1f);
    public static readonly Color TextColor = new Color(0.95f, 0.90f, 0.80f, 1f);
    public static readonly Color PanelColor = new Color(0.08f, 0.07f, 0.06f, 0.94f);

    public static Canvas CreateCanvas(string name, int sortingOrder, Transform parent = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (parent != null)
            go.transform.SetParent(parent, false);

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        return canvas;
    }

    public static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null)
            return;

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    public static RectTransform CreatePanel(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return (RectTransform)go.transform;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize,
        FontStyles style = FontStyles.Normal)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = TextColor;
        tmp.raycastTarget = false;
        return tmp;
    }

    public static void SetPreferredSize(GameObject go, Vector2 size)
    {
        ((RectTransform)go.transform).sizeDelta = size;
        var le = go.GetComponent<LayoutElement>();
        if (le == null)
            le = go.AddComponent<LayoutElement>();
        le.preferredWidth = size.x;
        le.preferredHeight = size.y;
    }

    public static Button CreateButton(string name, Transform parent, string label, Vector2 size, float fontSize,
        UnityAction onClick)
    {
        var rt = CreatePanel(name, parent, Color.white);
        SetPreferredSize(rt.gameObject, size);

        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = rt.GetComponent<Image>();

        var colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = ButtonHighlight;
        colors.selectedColor = ButtonColor;
        colors.pressedColor = ButtonPressed;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        var text = CreateText("Label", rt, label, fontSize, FontStyles.Bold);
        Stretch(text.rectTransform);

        if (onClick != null)
            button.onClick.AddListener(onClick);

        return button;
    }

    public static VerticalLayoutGroup AddVerticalLayout(GameObject go, float spacing, int padding)
    {
        var layout = go.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = spacing;
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return layout;
    }
}
