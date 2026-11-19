using UnityEngine;

public class CameraFollower : MonoBehaviour
{
    [Header("Target to follow")]
    public Transform targetCamera;  // 這裡掛 TPV Camera

    void LateUpdate()
    {
        if (targetCamera == null) return;

        // 完全跟隨位置
        transform.position = targetCamera.position;

        // 完全跟隨旋轉
        transform.rotation = targetCamera.rotation;
    }
}

