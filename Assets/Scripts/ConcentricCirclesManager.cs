
using UnityEngine;

public class ConcentricCirclesManager : MonoBehaviour
{
    public Transform FPVcamera;

    // 半徑：外 → 內
    private readonly float[] radii = new float[] { 0.3f, 0.15f };

    [Header("線寬設定")]
    public float normalLineWidth = 0.005f;
    public float warningLineWidth = 0.02f;

    [Header("顏色設定")]
    public Color normalColor = Color.white;
    public Color warningColor = Color.red;

    [Header("Occlusion")]
    [Range(0f, 1f)] public float occludedOpacity = 0.25f;

    [Header("圓周取樣數（LineRenderer）")]
    public int circleSegments = 100;

    private GameObject[] ringObjects;
    private LineRenderer[] ringLRs;

    void Start()
    {
        ringObjects = new GameObject[radii.Length];
        ringLRs = new LineRenderer[radii.Length];

        for (int i = 0; i < radii.Length; i++)
        {
            GameObject ring = new GameObject("Ring_" + i);
            ring.layer = LayerMask.NameToLayer("TPV_AR");
            ring.transform.SetParent(FPVcamera);
            ring.transform.localPosition = Vector3.zero;
            ring.transform.localRotation = Quaternion.identity;

            LineRenderer lr = ring.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = Mathf.Max(16, circleSegments);
            lr.widthMultiplier = normalLineWidth;

            Material mat = new Material(Resources.Load<Shader>("AR/OcclusionAwareRing"));
            mat.color = normalColor;
            mat.SetFloat("_OccludedAlpha", occludedOpacity);
            lr.sharedMaterial = mat;

            float angleStep = 2 * Mathf.PI / lr.positionCount;
            Vector3[] positions = new Vector3[lr.positionCount];
            float r = radii[i];
            for (int p = 0; p < lr.positionCount; p++)
            {
                float a = p * angleStep;
                positions[p] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            lr.SetPositions(positions);

            ringObjects[i] = ring;
            ringLRs[i] = lr;
        }
    }

    void Update()
    {
        foreach (var lr in ringLRs) lr.sharedMaterial.SetFloat("_OccludedAlpha", occludedOpacity);
        bool hitOuter = IsInsideRing(radii[0]);
        bool hitInner = IsInsideRing(radii[1]);

        if (hitInner)
        {
            // 內圈紅且變粗，外圈恢復
            ringLRs[1].widthMultiplier = warningLineWidth;
            ringLRs[1].sharedMaterial.color = warningColor;

            ringLRs[0].widthMultiplier = normalLineWidth;
            ringLRs[0].sharedMaterial.color = normalColor;
        }
        else if (hitOuter)
        {
            // 外圈變粗但維持白色，內圈維持白色與原線寬
            ringLRs[0].widthMultiplier = warningLineWidth;
            ringLRs[0].sharedMaterial.color = normalColor;

            ringLRs[1].widthMultiplier = normalLineWidth;
            ringLRs[1].sharedMaterial.color = normalColor;
        }
        else
        {
            // 都恢復白色與正常線寬
            foreach (var lr in ringLRs)
            {
                lr.widthMultiplier = normalLineWidth;
                lr.sharedMaterial.color = normalColor;
            }
        }
    }

    private void OnDestroy()
    {
        if (ringObjects == null) return;
        for (int i = 0; i < ringObjects.Length; i++)
        {
            if (ringLRs[i]) Destroy(ringLRs[i].sharedMaterial);
            if (ringObjects[i]) Destroy(ringObjects[i]);
        }
    }

    private bool IsInsideRing(float radius)
    {
        Vector3 checkPos = FPVcamera.position;
        checkPos.y = 0.01f;

        Collider[] hits = Physics.OverlapSphere(checkPos, radius);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("obstacle"))
                return true;
        }
        return false;
    }
}
