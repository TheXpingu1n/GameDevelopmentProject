using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

[System.Serializable]
public class RuneLine
{
    public string lineName;
    public MeshRenderer lineRenderer;
    public int bindrunePartnerIndex = -1;
    [HideInInspector] public bool isCarved;
}

public class SteleController : MonoBehaviour
{
    [Header("Materials")]
    public Material guideMaterial;
    public Material carvedMaterial;

    [Header("Rune Settings")]
    public RuneLine[] runeLines;
    public float maxHitDistance = 0.2f;
    public float angleTolerance = 5f;
    public float maxCarveDistance = 10f;
    public LayerMask steleHitMask = ~0;
    public float powerOscillationSpeed = 80f;

    [Header("Stele Health & Shatter")]
    public float maxIntegrity = 100f;
    public GameObject[] crackObjects;
    public GameObject intactSteleMesh;
    public GameObject shatteredSteleGroup;
    public float explosionForce = 200f;
    public float explosionRadius = 3f;

    [Header("Events")]
    public UnityEvent onSteleCompleted;
    public UnityEvent onSteleShattered;
    public UnityEvent onCleanStrike;
    public UnityEvent onOverStrike; 
    public UnityEvent<bool> onPowerMeterActiveChanged;
    public UnityEvent<float> onPowerValueChanged;
    public UnityEvent<float> onIntegrityChanged;

    [Header("Optional Player Link")]
    public PlayerController player;

    private float currentIntegrity;
    private int crackIndex;
    private bool isShattered;
    public bool isCompleted;
    public float CurrentIntegrity => currentIntegrity;
    private bool isAimingPower;
    private float powerTimer;
    private float currentPower;
    private Vector3 pendingHitPoint;
    private float pendingChiselAngle;

    private void Start()
    {
        currentIntegrity = maxIntegrity;

        foreach (var line in runeLines)
        {
            line.isCarved = false;
            if (line.lineRenderer != null)
                line.lineRenderer.material = guideMaterial;
        }

        foreach (var crack in crackObjects)
        {
            if (crack != null)
                crack.SetActive(false);
        }

        if (shatteredSteleGroup != null)
            shatteredSteleGroup.SetActive(false);

        onPowerMeterActiveChanged?.Invoke(false);
        onIntegrityChanged?.Invoke(currentIntegrity);
    }
    private void Update()
    {
        if (PauseMenu.IsPaused)
            return;

        if (isAimingPower)
        {
            powerTimer += Time.deltaTime;
            currentPower = Mathf.PingPong(powerTimer * powerOscillationSpeed, 100f);
            onPowerValueChanged?.Invoke(currentPower);

            if (Input.GetMouseButtonDown(0))
            {
                CancelPowerAim();
                EvaluateStrike(pendingHitPoint, pendingChiselAngle, currentPower);
            }
            else if (Input.GetMouseButtonDown(1))
            {
                CancelPowerAim();
            }
            return;
        }

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (player != null && player.IsLookingBack)
            return;

        if (Input.GetMouseButtonDown(0) && !isShattered && !isCompleted && Camera.main != null)
        {
            if (player != null && !player.HasStrikesRemaining)
                return;

            Ray ray = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, maxCarveDistance, steleHitMask, QueryTriggerInteraction.Ignore))
            {
                int nearest = FindNearestUncarvedLine(hit.point);
                if (nearest != -1)
                {
                    pendingHitPoint = hit.point;
                    pendingChiselAngle = runeLines[nearest].lineRenderer.transform.localEulerAngles.z;
                    StartPowerAim();
                }
            }
        }
    }

    private void StartPowerAim()
    {
        isAimingPower = true;
        powerTimer = 0f;
        currentPower = 0f;
        if (player != null) player.SetCarvingLocked(true);
        onPowerMeterActiveChanged?.Invoke(true);
        onPowerValueChanged?.Invoke(0f);
    }

    private void CancelPowerAim()
    {
        isAimingPower = false;
        if (player != null) player.SetCarvingLocked(false);
        onPowerMeterActiveChanged?.Invoke(false);
    }


    public void EvaluateStrike(Vector3 hitPoint, float chiselAngle, float powerValue)
    {
        if (isShattered || isCompleted) return;
        if (player != null && !player.HasStrikesRemaining) return;

        // Ignore weak hits (still costs 1 strike)
        if (powerValue < 45f)
        {
            if (player != null) player.ConsumeStrikes(1);
            return;
        }

        if (powerValue >= 75f)
        {
            ApplyCrack(25f);
            if (player != null) player.ConsumeStrikes(1);
            return;
        }

        int targetIndex = FindNearestUncarvedLine(hitPoint);
        if (targetIndex == -1)
        {
            ApplyCrack(15f);
            if (player != null) player.ConsumeStrikes(1);
            return;
        }

        RuneLine targetLine = runeLines[targetIndex];
        float lineAngle = targetLine.lineRenderer.transform.localEulerAngles.z;
        float angleDiff = Mathf.Abs(Mathf.DeltaAngle(chiselAngle, lineAngle));

        if (angleDiff > angleTolerance)
        {
            ApplyCrack(15f);
            if (player != null) player.ConsumeStrikes(1);
            return;
        }

        CarveLine(targetIndex);

        if (powerValue >= 65f && targetLine.bindrunePartnerIndex != -1)
            CarveLine(targetLine.bindrunePartnerIndex);

        onCleanStrike?.Invoke();
        CheckCompletion();

        // Consume the strike AFTER CheckCompletion() so winning on your final strike counts as a Win
        if (player != null)
            player.ConsumeStrikes(1);
    }

    private int FindNearestUncarvedLine(Vector3 hitPoint)
    {
        int bestIndex = -1;
        float closestDist = maxHitDistance;

        for (int i = 0; i < runeLines.Length; i++)
        {
            if (runeLines[i].isCarved || runeLines[i].lineRenderer == null)
                continue;

            Collider col = runeLines[i].lineRenderer.GetComponent<Collider>();
            Vector3 closestPoint = col != null
                ? col.ClosestPoint(hitPoint)
                : runeLines[i].lineRenderer.transform.position;

            float dist = Vector3.Distance(hitPoint, closestPoint);
            if (dist < closestDist)
            {
                closestDist = dist;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private void CarveLine(int index)
    {
        if (index < 0 || index >= runeLines.Length || runeLines[index].isCarved)
            return;

        runeLines[index].isCarved = true;
        runeLines[index].lineRenderer.material = carvedMaterial;
    }

    private void ApplyCrack(float damage)
    {
        currentIntegrity -= damage;
        onOverStrike?.Invoke();

        if (crackIndex < crackObjects.Length && crackObjects[crackIndex] != null)
        {
            crackObjects[crackIndex].SetActive(true);
            crackIndex++;
        }

        if (currentIntegrity <= 0f)
            ShatterStele();

        onIntegrityChanged?.Invoke(Mathf.Max(0f, currentIntegrity));
    }

    private void ShatterStele()
    {
        isShattered = true;

        if (intactSteleMesh != null)
            intactSteleMesh.SetActive(false);

        foreach (var line in runeLines)
        {
            if (line.lineRenderer != null)
                line.lineRenderer.gameObject.SetActive(false);
        }

        foreach (var crack in crackObjects)
        {
            if (crack != null)
                crack.SetActive(false);
        }

        if (shatteredSteleGroup != null)
        {
            shatteredSteleGroup.SetActive(true);

            foreach (var rb in shatteredSteleGroup.GetComponentsInChildren<Rigidbody>())
            {
                rb.AddExplosionForce(explosionForce, transform.position, explosionRadius, 0.5f);
                rb.AddTorque(Random.insideUnitSphere * 150f);
            }
        }

        onSteleShattered?.Invoke();
    }

    private void CheckCompletion()
    {
        foreach (var line in runeLines)
        {
            if (!line.isCarved) return;
        }

        isCompleted = true;
        onSteleCompleted?.Invoke();
    }
}
