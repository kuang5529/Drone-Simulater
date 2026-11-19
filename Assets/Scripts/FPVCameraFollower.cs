using UnityEngine;

public class FPVCameraFollower : MonoBehaviour
{
    [Header("Follow Settings")]
    public Transform drone;             // 無人機的 Transform
    public Vector3 positionOffset = new Vector3(0f, 0.085f, 0.05f); // 相對偏移量
    public Vector3 rotationOffset = new Vector3(15f, 0f, 0f);   // 相對旋轉補償

    void LateUpdate()
    {
        if (drone == null) return;

        // 位置跟隨
        transform.position = drone.position + positionOffset;

        // 旋轉跟隨，只跟隨 Y 軸
        Vector3 droneEuler = drone.rotation.eulerAngles;
        float yaw = droneEuler.y + rotationOffset.y;  // Y 軸旋轉
        transform.rotation = Quaternion.Euler(rotationOffset.x, yaw, rotationOffset.z);
    }

}

