using UnityEngine;
using System.Collections.Generic;

public class ZoneBuilder : MonoBehaviour
{
    public enum ZoneVisual { GizmosOnly, SemiTransparent, Invisible }

    [Header("Zone generation")]
    public int zoneCount = 9;      // 區塊數量
    public float startZ = 0.25f;  // 第一塊中心位置 Z
    public float stepZ = 0.5f;   // 每塊間距
    public float cubeSizeX = 10f;
    public float cubeSizeY = 3f;
    public float cubeDepth = 0.4f;
    public float cubeCenterY = 1f;

    [Header("Visual")]
    public ZoneVisual visualMode = ZoneVisual.GizmosOnly;
    public Color gizmoColor = new Color(0f, 1f, 0f, 0.5f);
    public Color semiColor = new Color(1f, 1f, 1f, 0.1f);

    private readonly List<Transform> zoneTf = new List<Transform>();

    void Start()
    {
        BuildZones();
    }

    public void BuildZones()
    {
        // 清掉舊的
        foreach (var t in zoneTf)
            if (t) Destroy(t.gameObject);
        zoneTf.Clear();

        for (int i = 0; i < zoneCount; i++)
        {
            float z = startZ + i * stepZ;

            // 建立 Cube
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"Zone_{z:F2}";
            go.transform.parent = transform;
            go.transform.position = new Vector3(0f, cubeCenterY, z);
            go.transform.localScale = new Vector3(cubeSizeX, cubeSizeY, cubeDepth);

            // Collider 設成 Trigger
            var bc = go.GetComponent<BoxCollider>();
            bc.isTrigger = true;

            // 視覺處理
            var rd = go.GetComponent<Renderer>();
            switch (visualMode)
            {
                case ZoneVisual.GizmosOnly:
                    if (rd) Destroy(rd);
                    break;
                case ZoneVisual.SemiTransparent:
                    if (rd)
                    {
                        var mat = new Material(Shader.Find("Standard"));
                        mat.color = semiColor;
                        rd.material = mat;
                    }
                    break;
                case ZoneVisual.Invisible:
                    if (rd) rd.enabled = false;
                    break;
            }

            zoneTf.Add(go.transform);
        }

        Debug.Log($"[ZoneBuilder] Built {zoneCount} cubes from Z={startZ:F2}, step={stepZ:F2}, mode={visualMode}.");
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (visualMode != ZoneVisual.GizmosOnly || zoneTf == null) return;
        Gizmos.color = gizmoColor;
        foreach (var t in zoneTf)
            if (t) Gizmos.DrawWireCube(t.position, t.localScale);
    }
#endif
}
