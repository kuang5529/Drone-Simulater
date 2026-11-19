using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShadowManager : MonoBehaviour
{
    public Transform FPVcamera;
    public ObstaclesManager obstacleMgr; // 拖入 obstacleManager
    private GameObject shadow;
    private Material shadowMat;
    private LineRenderer droneToShadowLine;
    //private LineRenderer shadowToObstacleLine;

    [Header("高度區間設定")]
    public float minHeight = 0.5f;  // 低於這高度 → 紅色
    public float maxHeight = 1.5f;  // 高於這高度 → 紅色
    public float heightOffset = 0.05f; // 調整高度偏移量

    [Header("透明度設定")]
    [Range(0f, 1f)]
    public float fixedAlpha = 0.5f; // 固定透明度

    void Start()
    {
        // 建立影子
        shadow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shadow.layer = LayerMask.NameToLayer("TPV_AR");
        shadow.transform.localScale = new Vector3(0.2f, 0.001f, 0.15f);
        Destroy(shadow.GetComponent<Collider>());

        shadowMat = new Material(Shader.Find("Standard"));
        shadowMat.color = new Color(0f, 0f, 0f, fixedAlpha);
        shadowMat.SetFloat("_Mode", 3);
        shadowMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        shadowMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        shadowMat.SetInt("_ZWrite", 0);
        shadowMat.DisableKeyword("_ALPHATEST_ON");
        shadowMat.EnableKeyword("_ALPHABLEND_ON");
        shadowMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        shadowMat.renderQueue = 3000;
        shadow.GetComponent<Renderer>().material = shadowMat;

        // 無人機→影子線
        GameObject lineObj1 = new GameObject("DroneToShadowLine");
        lineObj1.layer = LayerMask.NameToLayer("TPV_AR");
        droneToShadowLine = lineObj1.AddComponent<LineRenderer>();
        droneToShadowLine.positionCount = 2;
        droneToShadowLine.startWidth = 0.01f;
        droneToShadowLine.endWidth = 0.01f;
        droneToShadowLine.material = new Material(Shader.Find("Sprites/Default"));

        //// 影子→最近障礙物線
        //GameObject lineObj2 = new GameObject("ShadowToObstacleLine");
        //lineObj2.layer = LayerMask.NameToLayer("TPV_AR");
        //shadowToObstacleLine = lineObj2.AddComponent<LineRenderer>();
        //shadowToObstacleLine.positionCount = 2;
        //shadowToObstacleLine.startWidth = 0.01f;
        //shadowToObstacleLine.endWidth = 0.01f;
        //shadowToObstacleLine.material = new Material(Shader.Find("Sprites/Default"));
    }

    void Update()
    {
        Vector3 dronePos = FPVcamera.position;
        Vector3 shadowPos = new Vector3(dronePos.x, shadow.transform.localScale.y, dronePos.z);
        shadow.transform.position = shadowPos;

        // 根據高度決定顏色
        Color baseColor = (dronePos.y < minHeight - heightOffset || dronePos.y > maxHeight - heightOffset) ? Color.red : Color.black;
        baseColor.a = fixedAlpha;

        // 套用到影子
        shadowMat.color = baseColor;

        // 無人機→影子線
        droneToShadowLine.SetPosition(0, dronePos);
        droneToShadowLine.SetPosition(1, shadowPos);
        droneToShadowLine.startColor = baseColor;
        droneToShadowLine.endColor = baseColor;

        //// 影子→最近障礙物線（改成邊界點）
        //if (obstacleMgr != null && obstacleMgr.obstacles.Count > 0)
        //{
        //    GameObject nearest = null;
        //    float minDist = Mathf.Infinity;

        //    foreach (GameObject obs in obstacleMgr.obstacles)
        //    {
        //        float dist = Vector3.Distance(shadowPos, obs.transform.position);
        //        if (dist < minDist)
        //        {
        //            minDist = dist;
        //            nearest = obs;
        //        }
        //    }

        //    if (nearest != null)
        //    {
        //        shadowToObstacleLine.SetPosition(0, shadowPos);

        //        // 找到影子到障礙物表面最近點
        //        Collider obsCollider = nearest.GetComponent<Collider>();
        //        Vector3 obstacleSurfacePoint = obsCollider != null
        //            ? obsCollider.ClosestPoint(shadowPos)
        //            : nearest.transform.position;

        //        // 將 Y 軸固定在地面
        //        obstacleSurfacePoint.y = 0f;

        //        shadowToObstacleLine.SetPosition(1, obstacleSurfacePoint);

        //        // 連線顏色固定藍色
        //        Color obstacleLineColor = Color.blue;
        //        obstacleLineColor.a = fixedAlpha;
        //        shadowToObstacleLine.startColor = obstacleLineColor;
        //        shadowToObstacleLine.endColor = obstacleLineColor;
        //    }
        //}
    }
}
