using UnityEngine;

[RequireComponent(typeof(Collider))]
public class TPVZoneFollowerOnFPV : MonoBehaviour
{
    [Header("Refs")]
    public Transform TPVcamera;

    [Header("TPV base offset")]
    public float tpvBaseY = 2.46f, tpvBaseZ = -1.20f;

    [Header("Rules")]
    public float debounceSec = 0.5f;
    public int maxIndexDelta = 2;

    [Header("Smoothing")]
    public float smoothTime = 0.25f;
    public float maxSpeed = 10f;

    readonly float[] grid = new float[39];
    float lastMoveTime; int lastIdx = -1;
    float targetZWorld, zVelocity;

    // 同一個物件上的 Main
    private Main mainScript;

    void Awake()
    {
        for (int i = 0; i < grid.Length; i++) grid[i] = i * 0.1f;

        var col = GetComponent<Collider>();
        col.isTrigger = false;

        mainScript = GetComponent<Main>(); // 直接抓同物件上的 Main
        if (mainScript == null)
        {
            Debug.LogError("[TPVZoneFollowerOnFPV] 找不到 Main.cs，請確認已掛在 FPVcamera 上");
        }
            
    }

    void Start()
    {
        if (TPVcamera) targetZWorld = TPVcamera.position.z;
    }

    void Update()
    {
        if (!TPVcamera) return;
        if (mainScript == null || !IsMissionStarted()) return;

        var p = TPVcamera.position;
        p.y = tpvBaseY;
        p.z = Mathf.SmoothDamp(p.z, targetZWorld, ref zVelocity, smoothTime, maxSpeed);
        TPVcamera.position = p;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsMissionStarted()) return;
        //Debug.Log("觸發");
        TrySetTarget(other);
    }

    void OnTriggerStay(Collider other)
    {
        if (!IsMissionStarted()) return;
        //Debug.Log("連續觸發");
        TrySetTarget(other);
    }

    void TrySetTarget(Collider zone)
    {
        //Debug.Log("更新位置");
        //if (!zone.isTrigger || !zone.attachedRigidbody) return;
        //if (Time.time - lastMoveTime < debounceSec) return;

        float zoneZ = zone.transform.position.z;
        int cur = ClosestIndex(transform.position.z);
        int tgt = ClosestIndex(zoneZ);

        // <<< 忽略第一格 >>> 
        if (tgt == 0) return;

        int delta = tgt - cur;
        if (Mathf.Abs(delta) > maxIndexDelta)
            tgt = cur + Mathf.Clamp(delta, -maxIndexDelta, maxIndexDelta);

        if (tgt == lastIdx) return;

        float snappedZ = grid[tgt];
        targetZWorld = tpvBaseZ + snappedZ;

        lastIdx = tgt; lastMoveTime = Time.time;

        //Debug.Log("位置更新完成");
    }

    int ClosestIndex(float z)
    {
        if (z <= 0f) return 0;
        if (z >= 3.8f) return grid.Length - 1;
        int best = 0; float bestD = Mathf.Abs(grid[0] - z);
        for (int i = 1; i < grid.Length; i++)
        {
            float d = Mathf.Abs(grid[i] - z);
            if (d < bestD) { best = i; bestD = d; }
        }
        return best;
    }

    bool IsMissionStarted()
    {
        return mainScript != null &&
               (bool)typeof(Main).GetField("isMissionStarted",
                   System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                   .GetValue(mainScript);
    }
}


