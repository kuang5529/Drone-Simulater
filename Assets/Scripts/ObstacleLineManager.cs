using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ObstacleLineManager : MonoBehaviour
{
    public Transform FPVcamera;
    public ObstaclesManager obstacleMgr; // 拖入 obstacleManager
    private LineRenderer shadowToObstacleLine;

    [Header("透明度設定")]
    [Range(0f, 1f)]
    public float fixedAlpha = 0.5f; // 固定透明度

    [Header("距離閾值 (公尺)")]
    public float dangerDistance = 0.3f; // 30 公分

    void Start()
    {
        // 無人機→最近障礙物線
        GameObject lineObj2 = new GameObject("ShadowToObstacleLine");
        lineObj2.layer = LayerMask.NameToLayer("TPV_AR");
        shadowToObstacleLine = lineObj2.AddComponent<LineRenderer>();
        shadowToObstacleLine.positionCount = 2;
        shadowToObstacleLine.startWidth = 0.01f;
        shadowToObstacleLine.endWidth = 0.01f;
        shadowToObstacleLine.material = new Material(Shader.Find("Sprites/Default"));
    }

    void Update()
    {
        Vector3 dronePos = FPVcamera.position;

        if (obstacleMgr != null && obstacleMgr.obstacles.Count > 0)
        {
            GameObject nearest = null;
            float minDist = Mathf.Infinity;

            foreach (GameObject obs in obstacleMgr.obstacles)
            {
                float dist = Vector3.Distance(dronePos, obs.transform.position);
                if (dist < minDist)
                {
                    minDist = dist;
                    nearest = obs;
                }
            }

            if (nearest != null)
            {
                shadowToObstacleLine.SetPosition(0, dronePos);

                Collider obsCollider = nearest.GetComponent<Collider>();
                Vector3 obstacleSurfacePoint = obsCollider != null
                    ? obsCollider.ClosestPoint(dronePos)
                    : nearest.transform.position;

                shadowToObstacleLine.SetPosition(1, obstacleSurfacePoint);

                // 用表面最近點算距離
                float surfaceDist = Vector3.Distance(dronePos, obstacleSurfacePoint);

                // 根據距離決定顏色
                Color obstacleLineColor = (surfaceDist <= dangerDistance) ? Color.red : Color.blue;
                obstacleLineColor.a = fixedAlpha;

                shadowToObstacleLine.startColor = obstacleLineColor;
                shadowToObstacleLine.endColor = obstacleLineColor;
            }

        }
    }
}

