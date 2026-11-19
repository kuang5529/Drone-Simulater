using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class TPVShadowController : MonoBehaviour
{
    public Transform drone;           // 無人機
    public float groundY = 0f;        // 地面高度
    public float maxHeight = 3f;      // 無人機達到此高度時，shadow完全透明
    private Renderer shadowRenderer;
    private Material shadowMaterial;

    void Awake()
    {
        shadowRenderer = GetComponent<Renderer>();
        // 取得材質實例，避免修改到原本材質
        shadowMaterial = shadowRenderer.material;
    }

    void LateUpdate()
    {
        if (drone == null) return;

        // 1. XZ 跟隨無人機
        Vector3 pos = transform.position;
        pos.x = drone.position.x;
        pos.z = drone.position.z;
        pos.y = groundY; // 固定在地面高度
        transform.position = pos;

        // 2. 依照無人機高度改透明度
        float alpha = Mathf.Clamp01(1f - (drone.position.y / maxHeight));
        Color c = shadowMaterial.color;
        c.a = alpha;
        shadowMaterial.color = c;
    }
}

