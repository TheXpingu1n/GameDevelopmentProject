using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

[RequireComponent(typeof(Light))]
public class DayNightCycle : MonoBehaviour
{
    [Header("Timing")]
    [Tooltip("Seconds from noon until the world is completely dark.")]
    [Min(1f)] public float cycleDuration = 300f;
    public bool runOnStart = true;

    [Header("Sun path")]
    [Range(0f, 90f)] public float noonElevation = 85f;
    [Range(-45f, 0f)] public float endElevation = -15f;
    [Range(0f, 360f)] public float azimuth = 30f;
    [Tooltip("How far (degrees) the sun drifts sideways across the sky while it sets.")]
    public float azimuthDrift = 70f;

    [Header("Sun light")]
    public float noonIntensity = 1.3f;
    public Color noonColor = new Color(1f, 0.96f, 0.88f);
    public Color sunsetColor = new Color(1f, 0.45f, 0.18f);

    [Header("Ambient & fog")]
    public Color daySkyAmbient = new Color(0.55f, 0.65f, 0.80f);
    public Color dayEquatorAmbient = new Color(0.45f, 0.50f, 0.45f);
    public Color dayGroundAmbient = new Color(0.25f, 0.22f, 0.18f);
    public Color duskSkyAmbient = new Color(0.40f, 0.28f, 0.32f);
    public Color duskEquatorAmbient = new Color(0.45f, 0.28f, 0.20f);
    public Color dayFogColor = new Color(0.72f, 0.78f, 0.85f);
    public Color duskFogColor = new Color(0.55f, 0.33f, 0.25f);

    [Header("Events")]
    public UnityEvent onNightFell;

    public float Normalized => Mathf.Clamp01(elapsed / cycleDuration);
    public bool IsNight => Normalized >= 1f;

    private Light sun;
    private float elapsed;
    private bool nightInvoked;
    private Material originalSkybox;
    private Material skyboxInstance;
    private float baseSkyExposure = 1f;
    public float RemainingSeconds => Mathf.Max(0f, cycleDuration - elapsed);

    private void Awake()
    {
        sun = GetComponent<Light>();
    }

    public void SubtractTime(float seconds)
    {
        elapsed = Mathf.Clamp(elapsed + seconds, 0f, cycleDuration);
        Apply();
    }

    private void OnEnable()
    {
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;

        originalSkybox = RenderSettings.skybox;
        if (originalSkybox != null && originalSkybox.HasProperty("_Exposure"))
        {
            baseSkyExposure = originalSkybox.GetFloat("_Exposure");
            skyboxInstance = new Material(originalSkybox) { name = originalSkybox.name + " (Runtime)" };
            RenderSettings.skybox = skyboxInstance;
        }

        Apply();
    }

    private void OnDisable()
    {
        if (skyboxInstance != null)
        {
            if (RenderSettings.skybox == skyboxInstance)
                RenderSettings.skybox = originalSkybox;
            Destroy(skyboxInstance);
            skyboxInstance = null;
        }
    }

    private void Update()
    {
        if (!runOnStart || IsNight)
            return;

        elapsed += Time.deltaTime;
        Apply();

        if (IsNight && !nightInvoked)
        {
            nightInvoked = true;
            onNightFell?.Invoke();
        }
    }

    public void SetNormalized(float t)
    {
        elapsed = Mathf.Clamp01(t) * cycleDuration;
        nightInvoked = IsNight;
        Apply();
    }

    private void Apply()
    {
        if (sun == null)
            sun = GetComponent<Light>();

        float t = Normalized;
        float elevation = Mathf.Lerp(noonElevation, endElevation, t);
        transform.rotation = Quaternion.Euler(elevation, azimuth + azimuthDrift * t, 0f);

        float height = Mathf.Sin(elevation * Mathf.Deg2Rad);
        float endHeight = Mathf.Sin(endElevation * Mathf.Deg2Rad);

        float sunFactor = Smooth(Mathf.InverseLerp(-0.02f, 0.3f, height));
        float dayFactor = Smooth(Mathf.InverseLerp(endHeight, 0.35f, height));
        float warm = 1f - Smooth(Mathf.InverseLerp(0.05f, 0.55f, height));

        sun.color = Color.Lerp(noonColor, sunsetColor, warm);
        sun.intensity = noonIntensity * sunFactor;
        sun.enabled = sun.intensity > 0.001f;

        RenderSettings.ambientSkyColor = Color.Lerp(daySkyAmbient, duskSkyAmbient, warm) * dayFactor;
        RenderSettings.ambientEquatorColor = Color.Lerp(dayEquatorAmbient, duskEquatorAmbient, warm) * dayFactor;
        RenderSettings.ambientGroundColor = dayGroundAmbient * dayFactor;
        RenderSettings.fogColor = Color.Lerp(dayFogColor, duskFogColor, warm) * dayFactor;
        RenderSettings.reflectionIntensity = dayFactor;

        if (skyboxInstance != null)
            skyboxInstance.SetFloat("_Exposure", baseSkyExposure * dayFactor);
    }

    private static float Smooth(float x)
    {
        return x * x * (3f - 2f * x);
    }
}
