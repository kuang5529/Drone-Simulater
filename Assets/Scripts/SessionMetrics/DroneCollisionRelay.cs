using System;
using UnityEngine;

/// <summary>
/// 只負責轉發無人機機身的物理碰撞事件（不影響任何控制）。由 SessionMetricsRecorder 在執行時掛上。
/// </summary>
[DisallowMultipleComponent]
public class DroneCollisionRelay : MonoBehaviour
{
    public event Action<Collision> CollisionEntered;
    public event Action<Collision> CollisionExited;

    private void OnCollisionEnter(Collision c) => CollisionEntered?.Invoke(c);
    private void OnCollisionExit(Collision c) => CollisionExited?.Invoke(c);
}
