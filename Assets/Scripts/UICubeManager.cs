using UnityEngine;

public class UICubeManager : MonoBehaviour
{
    [Header("References")]
    //public Transform drone;
    public Transform FPVcamera;

    [Header("Settings")]
    public float detectionRadius = 0.3f; // 水平偵測半徑
    public float minHeight = 0.5f; // 最低高度
    public float maxHeight = 1.5f; // 最高高度
    public float heightOffset = 0.05f; // 高度偏移量
    public LayerMask obstacleLayer;

    [Header("Axis References")]
    public Renderer upAxis;
    public Renderer downAxis;
    public Renderer frontAxis;
    public Renderer backAxis;
    public Renderer leftAxis;
    public Renderer rightAxis;

    [Header("Colors")]
    public Color safeColor = Color.white;
    public Color warningColor = Color.red;
    public Color frontSafeColor = Color.magenta; // 前軸安全色
    private Quaternion baseRotation;
    private void Start()
    {
        // 記錄起始角度 (就是 Inspector 裡設定的值)
        baseRotation = transform.rotation;
    }
    private void Update()
    {
        if (FPVcamera == null) return;

        // 先跟隨相機旋轉，再套用基礎偏移
        transform.rotation = FPVcamera.rotation * baseRotation;

        // ---- 初始化水平軸顏色 ----
        Color frontColor = frontSafeColor;
        Color backColor = safeColor;
        Color leftColor = safeColor;
        Color rightColor = safeColor;

        // ---- 水平方向偵測 (前後左右) ----
        Collider[] hits = Physics.OverlapSphere(FPVcamera.position, detectionRadius, obstacleLayer);
        foreach (Collider hit in hits)
        {
            Vector3 worldDir = (hit.transform.position - FPVcamera.position).normalized;
            Vector3 localDir = FPVcamera.InverseTransformDirection(worldDir);

            if (localDir.z > 0.5f) frontColor = warningColor;
            if (localDir.z < -0.5f) backColor = warningColor;
            if (localDir.x > 0.5f) rightColor = warningColor;
            if (localDir.x < -0.5f) leftColor = warningColor;
        }

        // ---- 垂直方向偵測 (上下) ----
        float height = FPVcamera.position.y;

        if (upAxis) { 
            upAxis.gameObject.SetActive(height > maxHeight - heightOffset);
            upAxis.material.color = height > maxHeight - heightOffset ? warningColor : safeColor;
        }
        if (downAxis)
        {
            downAxis.gameObject.SetActive(height < minHeight - heightOffset);
            downAxis.material.color = height < minHeight - heightOffset ? warningColor : safeColor;
        }

        // ---- 更新水平軸顏色 ----
        if (frontAxis) frontAxis.material.color = frontColor;
        if (backAxis) backAxis.material.color = backColor;
        if (leftAxis) leftAxis.material.color = leftColor;
        if (rightAxis) rightAxis.material.color = rightColor;
    }
}
