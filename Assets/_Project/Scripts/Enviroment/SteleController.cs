using UnityEngine;

[System.Serializable]
public class RuneLine
{
    public string lineName;
    public MeshRenderer lineRenderer;
    public int bindrunePartnerIndex = -1; // Set to partner line index if part of a Bindrune, otherwise -1
    [HideInInspector] public bool isCarved;
}

public class SteleController : MonoBehaviour
{
    [Header("Materials")]
    public Material guideMaterial;
    public Material carvedMaterial;

    [Header("Rune Setup")]
    public RuneLine[] runeLines;
    public float maxHitDistance = 0.4f;
    public float angleTolerance = 5f;

    [Header("Integrity & Cracks")]
    public float maxIntegrity = 100f;
    public GameObject[] crackObjects;
    public GameObject intactSteleMesh;
    public GameObject shatteredSteleGroup;

    [Header("Debug Testing (Remove after integration)")]
    public float testPower = 50f;
    public bool autoMatchAngleInTest = true;

    private float currentIntegrity;
    private int currentCrackIndex = 0;
    private bool isShattered = false;

    private void Start()
    {
        currentIntegrity = maxIntegrity;

        // Initialize all rune lines to guide material
        for (int i = 0; i < runeLines.Length; i++)
        {
            runeLines[i].isCarved = false;
            if (runeLines[i].lineRenderer != null)
            {
                runeLines[i].lineRenderer.material = guideMaterial;
            }
        }

        // Hide cracks and shattered pieces at start
        for (int i = 0; i < crackObjects.Length; i++)
        {
            if (crackObjects[i] != null)
                crackObjects[i].SetActive(false);
        }

        if (shatteredSteleGroup != null)
            shatteredSteleGroup.SetActive(false);
    }

    private void Update()
    {
        // Temporary keyboard controls to switch test power
        if (Input.GetKeyDown(KeyCode.Alpha1)) testPower = 50f; // Normal carve
        if (Input.GetKeyDown(KeyCode.Alpha2)) testPower = 70f; // Bindrune carve
        if (Input.GetKeyDown(KeyCode.Alpha3)) testPower = 85f; // Overpower crack

        // Temporary mouse click test on the stele
        if (Input.GetMouseButtonDown(0) && !isShattered)
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                int nearestIdx = FindNearestUncarvedLine(hit.point);
                float angleToSend = (autoMatchAngleInTest && nearestIdx != -1)
                ? runeLines[nearestIdx].lineRenderer.transform.localEulerAngles.z
                : 0f;


                EvaluateStrike(hit.point, angleToSend, testPower);
            }
        }
    }

    // Main entry point for the player's chisel script
    public void EvaluateStrike(Vector3 hitPoint, float chiselAngle, float powerValue)
    {
        if (isShattered) return;

        // Power too weak: no carve, no damage
        if (powerValue < 45f)
        {
            Debug.Log("Strike too weak.");
            return;
        }

        // Power too strong: damages the stele
        if (powerValue >= 75f)
        {
            ApplyCrack(25f);
            return;
        }

        int targetIndex = FindNearestUncarvedLine(hitPoint);
        if (targetIndex == -1)
        {
            // Missed all rune lines
            ApplyCrack(15f);
            return;
        }

        RuneLine targetLine = runeLines[targetIndex];
        float actualLineAngle = targetLine.lineRenderer.transform.localEulerAngles.z;
        float angleDiff = Mathf.Abs(Mathf.DeltaAngle(chiselAngle, actualLineAngle));

        if (angleDiff > angleTolerance)
        {
            // Wrong chisel angle
            ApplyCrack(15f);
            return;
        }

        // Valid strike: carve single line or bindrune pair
        CarveLine(targetIndex);

        if (powerValue >= 65f && targetLine.bindrunePartnerIndex != -1)
        {
            CarveLine(targetLine.bindrunePartnerIndex);
        }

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

            // Measure distance to the nearest point on the line's collider instead of its center
            Collider lineCol = runeLines[i].lineRenderer.GetComponent<Collider>();
            Vector3 targetPoint = (lineCol != null)
                ? lineCol.ClosestPoint(hitPoint)
                : runeLines[i].lineRenderer.transform.position;

            float dist = Vector3.Distance(hitPoint, targetPoint);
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

        if (currentCrackIndex < crackObjects.Length && crackObjects[currentCrackIndex] != null)
        {
            crackObjects[currentCrackIndex].SetActive(true);
            currentCrackIndex++;
        }

        if (currentIntegrity <= 0f)
        {
            ShatterStele();
        }
    }

    private void ShatterStele()
    {
        isShattered = true;

        if (intactSteleMesh != null)
            intactSteleMesh.SetActive(false);

        for (int i = 0; i < runeLines.Length; i++)
        {
            if (runeLines[i].lineRenderer != null)
                runeLines[i].lineRenderer.gameObject.SetActive(false);
        }

        if (shatteredSteleGroup != null)
            shatteredSteleGroup.SetActive(true);

        Debug.Log("Stele Shattered!");
    }

    private void CheckCompletion()
    {
        for (int i = 0; i < runeLines.Length; i++)
        {
            if (!runeLines[i].isCarved)
                return;
        }

        Debug.Log("ALU Inscription Complete!");
    }
}

