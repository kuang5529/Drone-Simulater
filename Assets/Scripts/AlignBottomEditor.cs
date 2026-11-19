using UnityEngine;

[ExecuteAlways] // 在編輯模式和運行時都執行
public class AlignBottomEditor : MonoBehaviour
{
    [Tooltip("底部對齊的 Y 座標")]
    public float groundY = 0f;

    void Update()
    {
        AlignBottom();
    }

    void AlignBottom()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        // 計算模型包圍盒
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
        {
            bounds.Encapsulate(r.bounds);
        }

        // 計算 offset
        float bottomY = bounds.min.y;
        float offset = groundY - bottomY;

        // 移動模型
        transform.position += new Vector3(0, offset, 0);
    }
}

