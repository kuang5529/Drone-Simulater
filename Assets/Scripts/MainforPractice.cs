using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class MainforPractice : MonoBehaviour
{
    [Header("Drone & Camera")]
    public Transform drone;
    public Transform FPVcamera;
    public Transform TPVcamera;

    [Header("Mission Boundary")]
    public float minX = -1.1f;
    public float maxX = 1.1f;
    public float maxY = 1.5f;
    public float minZ = -1.0f;
    public float maxZ = 5.0f;

    [Header("UI Panels")]
    public GameObject TakeOffPanel;
    public GameObject OutofLeft;
    public GameObject OutofRight;
    public GameObject OutofUp;
    public GameObject OutofForward;
    public GameObject OutofBackward;
    public GameObject LandPanel;
    public GameObject InputHeldTooLongUI;

    [Header("TPV base offset")]
    public float tpvBaseY = 2.46f, tpvBaseZ = -1.20f;

    [Header("Rules")]
    public float debounceSec = 0.5f;
    public int maxIndexDelta = 2;

    [Header("Smoothing")]
    public float smoothTime = 0.25f;
    public float maxSpeed = 10f;

    private DroneController droneController;
    private Coroutine leftBoundaryCoroutine;
    private Coroutine rightBoundaryCoroutine;
    private Coroutine upBoundaryCoroutine;
    private Coroutine forwardBoundaryCoroutine;
    private Coroutine backwardBoundaryCoroutine;

    // TPV 相機控制用
    private readonly float[] grid = new float[39];
    private float lastMoveTime;
    private int lastIdx = -1;
    private float targetZWorld, zVelocity;

    // 用來記錄上一幀的飛行狀態
    private bool wasFlying = false;

    void Awake()
    {
        // 初始化格子
        for (int i = 0; i < grid.Length; i++) grid[i] = i * 0.1f;

        var col = GetComponent<Collider>();
        col.isTrigger = false;
    }

    void Start()
    {
        HideAllUI();
        droneController = drone.GetComponent<DroneController>();

        if (TPVcamera) targetZWorld = TPVcamera.position.z;
    }

    void Update()
    {
        if (droneController != null)
        {
            // ===== 起飛瞬間 =====
            if (!wasFlying && droneController.isFlying)
            {
                droneController.isHeldTooLong = false;
                InputHeldTooLongUI.SetActive(false);

                TakeOffPanel.SetActive(true);
                StartCoroutine(HideStartPanelAfterDelay(1.5f));
            }

            // ===== 降落瞬間 =====
            if (wasFlying && !droneController.isFlying)
            {
                LandPanel.SetActive(true);
                StartCoroutine(HideLandPanelAfterDelay(1.5f));
            }

            // ===== 按太久觸發自動降落 =====
            if (droneController.isHeldTooLong && droneController.isFlying)
            {
                droneController.isFlying = false; // 強制降落
                InputHeldTooLongUI.SetActive(true);
                StartCoroutine(HideInputHeldTooLongAfterDelay(1.5f));
            }

            wasFlying = droneController.isFlying;
        }

        // 邊界檢查
        Vector3 pos = FPVcamera.localPosition;
        CheckBoundary(pos);

        if (Input.GetKeyDown(KeyCode.C))
            SwitchCamera();

        // ===== 更新 TPV camera 位置 =====
        if (TPVcamera && IsMissionStarted())
        {
            var p = TPVcamera.position;
            p.y = tpvBaseY;
            p.z = Mathf.SmoothDamp(p.z, targetZWorld, ref zVelocity, smoothTime, maxSpeed);
            TPVcamera.position = p;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsMissionStarted()) return;
        TrySetTarget(other);
    }

    void OnTriggerStay(Collider other)
    {
        if (!IsMissionStarted()) return;
        TrySetTarget(other);
    }

    void TrySetTarget(Collider zone)
    {
        float zoneZ = zone.transform.position.z;
        int cur = ClosestIndex(transform.position.z);
        int tgt = ClosestIndex(zoneZ);

        // 忽略第一格
        if (tgt == 0) return;

        int delta = tgt - cur;
        if (Mathf.Abs(delta) > maxIndexDelta)
            tgt = cur + Mathf.Clamp(delta, -maxIndexDelta, maxIndexDelta);

        if (tgt == lastIdx) return;

        float snappedZ = grid[tgt];
        targetZWorld = tpvBaseZ + snappedZ;

        lastIdx = tgt; lastMoveTime = Time.time;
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
        return droneController != null && droneController.isFlying;
    }

    // ====== UI 與 Camera 切換輔助函式 ======
    private IEnumerator HideStartPanelAfterDelay(float delay) { yield return new WaitForSeconds(delay); TakeOffPanel.SetActive(false); }
    private IEnumerator HideLandPanelAfterDelay(float delay) { yield return new WaitForSeconds(delay); LandPanel.SetActive(false); }
    private IEnumerator HideInputHeldTooLongAfterDelay(float delay) { yield return new WaitForSeconds(delay); InputHeldTooLongUI.SetActive(false); }

    private void CheckBoundary(Vector3 pos)
    {
        HandleSingleBoundary(pos.x < minX, ref leftBoundaryCoroutine, OutofLeft);
        HandleSingleBoundary(pos.x > maxX, ref rightBoundaryCoroutine, OutofRight);
        HandleSingleBoundary(pos.y > maxY, ref upBoundaryCoroutine, OutofUp);
        HandleSingleBoundary(pos.z > maxZ, ref forwardBoundaryCoroutine, OutofForward);
        HandleSingleBoundary(pos.z < minZ, ref backwardBoundaryCoroutine, OutofBackward);
    }

    private void HandleSingleBoundary(bool isOut, ref Coroutine coroutineRef, GameObject ui)
    {
        if (isOut)
        {
            if (coroutineRef == null)
                coroutineRef = StartCoroutine(HandleBoundary(ui));
        }
        else
        {
            ui.SetActive(false);
            if (coroutineRef != null)
            {
                StopCoroutine(coroutineRef);
                coroutineRef = null;
            }
        }
    }

    private IEnumerator HandleBoundary(GameObject boundaryUI)
    {
        boundaryUI.SetActive(true);
        yield return new WaitForSeconds(1.5f);

        if (droneController.isFlying)
            droneController.isFlying = false; // 強制降落

        boundaryUI.SetActive(false);

        LandPanel.SetActive(true);
        yield return new WaitForSeconds(1.5f);
        LandPanel.SetActive(false);
    }

    private void SwitchCamera()
    {
        bool fpvActive = FPVcamera.gameObject.activeSelf;
        FPVcamera.gameObject.SetActive(!fpvActive);
        TPVcamera.gameObject.SetActive(fpvActive);
    }

    private void HideAllUI()
    {
        OutofLeft.SetActive(false);
        OutofRight.SetActive(false);
        OutofUp.SetActive(false);
        OutofForward.SetActive(false);
        OutofBackward.SetActive(false);
        TakeOffPanel.SetActive(false);
        LandPanel.SetActive(false);
        InputHeldTooLongUI.SetActive(false);
    }
}
