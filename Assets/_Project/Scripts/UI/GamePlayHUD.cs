using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameplayHUD : MonoBehaviour
{
    [Header("Scene References (auto-found if empty)")]
    [SerializeField] private PlayerController player;
    [SerializeField] private SteleController stele;
    [SerializeField] private DayNightCycle dayNight;
    [SerializeField] private RomanOfficerAI officer;

    private TextMeshProUGUI strikesText;
    private TextMeshProUGUI integrityText;
    private TextMeshProUGUI daylightText;
    private TextMeshProUGUI oilText;
    private TextMeshProUGUI stanceText;
    private TextMeshProUGUI suspicionText;

    private Image lampWarningOverlay;
    private GameObject powerBarRoot;
    private RectTransform powerNeedle;
    private float powerBarWidth = 520f;

    private void Awake()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (stele == null) stele = FindFirstObjectByType<SteleController>();
        if (dayNight == null) dayNight = FindFirstObjectByType<DayNightCycle>();
        if (officer == null) officer = FindFirstObjectByType<RomanOfficerAI>();

        BuildHUD();
    }

    private void OnEnable()
    {
        if (player != null)
        {
            player.onStrikesChanged.AddListener(UpdateStrikes);
            player.onLampOilChanged.AddListener(_ => UpdateOil());
            player.onTorchChanged.AddListener(_ => UpdateOil());
            player.onHidingChanged.AddListener(UpdateStance);
        }

        if (stele != null)
        {
            stele.onIntegrityChanged.AddListener(UpdateIntegrity);
            stele.onPowerMeterActiveChanged.AddListener(SetPowerBarVisible);
            stele.onPowerValueChanged.AddListener(UpdatePowerNeedle);
        }

        if (officer != null)
        {
            officer.onSuspicionChanged.AddListener(UpdateSuspicion);
            officer.onLampWarningChanged.AddListener(SetLampWarning);
        }
    }

    private void Start()
    {
        if (player != null)
        {
            UpdateStrikes(player.RemainingStrikes);
            UpdateOil();
            UpdateStance(player.IsHiding);
        }
        if (stele != null)
            UpdateIntegrity(stele.CurrentIntegrity);

        UpdateSuspicion(0f);
        SetLampWarning(false);
        SetPowerBarVisible(false);
    }

    private void Update()
    {
        if (dayNight != null && daylightText != null)
            daylightText.text = $"Daylight: {Mathf.CeilToInt(dayNight.RemainingSeconds)}s";
    }

    private void BuildHUD()
    {
        Canvas canvas = UIFactory.CreateCanvas("GameplayHUDCanvas", 10, transform);

        // Orange screen-edge warning (when torch is ON within 35u of Officer)
        RectTransform warnRt = UIFactory.CreatePanel("LampWarning", canvas.transform, new Color(1f, 0.45f, 0.05f, 0.28f));
        UIFactory.Stretch(warnRt);
        lampWarningOverlay = warnRt.GetComponent<Image>();
        lampWarningOverlay.raycastTarget = false;
        lampWarningOverlay.enabled = false;

        // Top-left status box
        RectTransform box = UIFactory.CreatePanel("StatsPanel", canvas.transform, new Color(0.06f, 0.05f, 0.045f, 0.78f));
        box.GetComponent<Image>().raycastTarget = false;
        box.anchorMin = box.anchorMax = new Vector2(0f, 1f);
        box.pivot = new Vector2(0f, 1f);
        box.anchoredPosition = new Vector2(24f, -24f);
        box.sizeDelta = new Vector2(320f, 210f);

        var layout = UIFactory.AddVerticalLayout(box.gameObject, 6f, 16);
        layout.childAlignment = TextAnchor.UpperLeft;

        strikesText = AddStatRow(box, "Strikes: 9");
        integrityText = AddStatRow(box, "Integrity: 100%");
        daylightText = AddStatRow(box, "Daylight: 180s");
        oilText = AddStatRow(box, "Lamp Oil: 100% [OFF]");
        stanceText = AddStatRow(box, "Stance: Standing [H]");

        // Top-center suspicion readout
        RectTransform suspPanel = UIFactory.CreatePanel("SuspicionPanel", canvas.transform, new Color(0.06f, 0.05f, 0.045f, 0.78f));
        suspPanel.GetComponent<Image>().raycastTarget = false;
        suspPanel.anchorMin = suspPanel.anchorMax = new Vector2(0.5f, 1f);
        suspPanel.pivot = new Vector2(0.5f, 1f);
        suspPanel.anchoredPosition = new Vector2(0f, -24f);
        suspPanel.sizeDelta = new Vector2(280f, 52f);

        suspicionText = UIFactory.CreateText("SuspicionText", suspPanel, "Patrol Suspicion: 0%", 24f, FontStyles.Bold);
        UIFactory.Stretch(suspicionText.rectTransform);

        // Bottom-center Power Meter (visible during Click 1 -> Click 2)
        RectTransform barBg = UIFactory.CreatePanel("PowerMeter", canvas.transform, new Color(0.08f, 0.07f, 0.06f, 0.92f));
        barBg.GetComponent<Image>().raycastTarget = false;
        barBg.anchorMin = barBg.anchorMax = new Vector2(0.5f, 0f);
        barBg.pivot = new Vector2(0.5f, 0f);
        barBg.anchoredPosition = new Vector2(0f, 60f);
        barBg.sizeDelta = new Vector2(powerBarWidth + 16f, 56f);
        powerBarRoot = barBg.gameObject;

        // Zone segments: 0-44 Weak | 45-64 Clean | 65-75 Bindrune Gold | 76-100 Crack Red
        CreateZone(barBg, 0.00f, 0.45f, new Color(0.45f, 0.45f, 0.45f, 0.85f));
        CreateZone(barBg, 0.45f, 0.65f, new Color(0.20f, 0.65f, 0.85f, 0.95f));
        CreateZone(barBg, 0.65f, 0.75f, new Color(0.95f, 0.72f, 0.12f, 1.00f));
        CreateZone(barBg, 0.75f, 1.00f, new Color(0.82f, 0.18f, 0.18f, 0.95f));

        powerNeedle = UIFactory.CreatePanel("Needle", barBg, Color.white);
        powerNeedle.GetComponent<Image>().raycastTarget = false;
        powerNeedle.anchorMin = powerNeedle.anchorMax = new Vector2(0f, 0.5f);
        powerNeedle.sizeDelta = new Vector2(6f, 48f);

        TextMeshProUGUI hint = UIFactory.CreateText("Hint", barBg, "Click to Strike (Right-Click Cancel)", 20f, FontStyles.Bold);
        hint.rectTransform.anchorMin = new Vector2(0f, 1f);
        hint.rectTransform.anchorMax = new Vector2(1f, 1f);
        hint.rectTransform.anchoredPosition = new Vector2(0f, 22f);
        hint.rectTransform.sizeDelta = new Vector2(0f, 30f);
    }

    private TextMeshProUGUI AddStatRow(RectTransform parent, string initial)
    {
        var txt = UIFactory.CreateText("Stat", parent, initial, 24f, FontStyles.Bold);
        txt.alignment = TextAlignmentOptions.Left;
        UIFactory.SetPreferredSize(txt.gameObject, new Vector2(288f, 30f));
        return txt;
    }

    private void CreateZone(RectTransform parent, float minX, float maxX, Color color)
    {
        RectTransform rt = UIFactory.CreatePanel("Zone", parent, color);
        rt.GetComponent<Image>().raycastTarget = false;
        rt.anchorMin = new Vector2(minX, 0f);
        rt.anchorMax = new Vector2(maxX, 1f);
        rt.offsetMin = new Vector2(8f, 8f);
        rt.offsetMax = new Vector2(-8f, -8f);
    }

    private void UpdateStrikes(int strikes) => strikesText.text = $"Strikes: {strikes}";
    private void UpdateIntegrity(float hp) => integrityText.text = $"Integrity: {Mathf.CeilToInt(hp)}%";
    private void UpdateOil()
    {
        if (player == null) return;
        oilText.text = $"Lamp Oil: {Mathf.CeilToInt(player.LampOil)}% [{(player.TorchOn ? "ON" : "OFF")}]";
    }
    private void UpdateStance(bool hiding) => stanceText.text = hiding ? "Stance: HIDING (In Cover)" : "Stance: Exposed (Find Cover)";
    private void UpdateSuspicion(float val) => suspicionText.text = $"Patrol Suspicion: {Mathf.RoundToInt(val)}%";
    private void SetLampWarning(bool active) => lampWarningOverlay.enabled = active;
    private void SetPowerBarVisible(bool active) => powerBarRoot.SetActive(active);

    private void UpdatePowerNeedle(float power0To100)
    {
        float x = 8f + (Mathf.Clamp(power0To100, 0f, 100f) / 100f) * powerBarWidth;
        powerNeedle.anchoredPosition = new Vector2(x, 0f);
    }
}