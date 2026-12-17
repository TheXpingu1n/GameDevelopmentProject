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

    private float currentIntegrity;
    private int crackIndex;
    private bool isShattered;
    private bool isCompleted;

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
    }
    private void Update()
    {
        // Ignore clicks while paused or when clicking on UI (e.g. the pause button).
        if (PauseMenu.IsPaused)
            return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (Input.GetMouseButtonDown(0) && !isShattered)
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                int nearest = FindNearestUncarvedLine(hit.point);
                float angle = nearest != -1
                    ? runeLines[nearest].lineRenderer.transform.localEulerAngles.z
                    : 0f;

                EvaluateStrike(hit.point, angle, 50f);
            }
        }
    }


    public void EvaluateStrike(Vector3 hitPoint, float chiselAngle, float powerValue)
    {
        if (isShattered || isCompleted) return;

        // Ignore weak hits
        if (powerValue < 45f) return;

        if (powerValue >= 75f)
        {
            ApplyCrack(25f);
            return;
        }

        int targetIndex = FindNearestUncarvedLine(hitPoint);
        if (targetIndex == -1)
        {
            ApplyCrack(15f);
            return;
        }

        RuneLine targetLine = runeLines[targetIndex];
        float lineAngle = targetLine.lineRenderer.transform.localEulerAngles.z;
        float angleDiff = Mathf.Abs(Mathf.DeltaAngle(chiselAngle, lineAngle));

        if (angleDiff > angleTolerance)
        {
            ApplyCrack(15f);
            return;
        }

        CarveLine(targetIndex);

        if (powerValue >= 65f && targetLine.bindrunePartnerIndex != -1)
            CarveLine(targetLine.bindrunePartnerIndex);

        CheckCompletion();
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

        if (crackIndex < crackObjects.Length && crackObjects[crackIndex] != null)
        {
            crackObjects[crackIndex].SetActive(true);
            crackIndex++;
        }

        if (currentIntegrity <= 0f)
            ShatterStele();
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
