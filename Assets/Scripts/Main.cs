using System.Collections;
using UnityEngine;

public class Main : MonoBehaviour
{
    [Header("Drone & Camera")]
    public Transform drone;
    public Transform FPVcamera;
    public Transform TPVcamera;
    public bool allowCameraSwitch = true;

    [Header("Mission Boundary")]
    public float minX = -1.1f;
    public float maxX = 1.1f;
    public float maxY = 1.5f;
    public float minZ = -1.0f;
    public float maxZ = 5.0f;
    public float EndLine = 4.2f;

    [Header("UI Panels")]
    public GameObject TakeOffPanel;   // 新增：起飛提示
    public GameObject StartPanel;     // 任務開始提示
    public GameObject OutofLeft;
    public GameObject OutofRight;
    public GameObject OutofUp;
    public GameObject OutofForward;
    public GameObject OutofBackward;
    public GameObject Task1FinishedUI;
    public GameObject LandPanel;
    public GameObject InputHeldTooLongUI;

    private bool hasShownLandPanel = false;
    private bool hasShownInputHeldTooLong = false;

    private bool isMissionStarted = false;
    private bool isMissionFinished = false;
    public bool IsMissionStarted => isMissionStarted;
    /// <summary>按空白鍵開始任務前的檢查（由 QRScanMissionManager 設定，例如未填受測者名稱時禁止開始）。</summary>
    public System.Func<bool> CanStartMission;
    public bool IsMissionFinished => isMissionFinished;
    private bool hasShownTakeOff = false;   // 新增：避免 TakeOffPanel 重複顯示
    private float startTime = 0f;

    private DroneController droneController;
    private OutofRangeLogger logger;
    private bool isRecoredStarted = false;

    private Coroutine leftBoundaryCoroutine;
    private Coroutine rightBoundaryCoroutine;
    private Coroutine upBoundaryCoroutine;
    private Coroutine forwardBoundaryCoroutine;
    private Coroutine backwardBoundaryCoroutine;

    void Start()
    {
        HideAllUI();
        droneController = drone.GetComponent<DroneController>();
        logger = FindObjectOfType<OutofRangeLogger>();
    }

    void Update()
    {
        if (droneController != null)
        {
            // === (1) 起飛提示 ===
            if (droneController.isFlying && !isMissionStarted && !hasShownTakeOff)
            {
                hasShownTakeOff = true;
                TakeOffPanel.SetActive(true);
                StartCoroutine(HideTakeOffPanelAfterDelay(1.5f));

                if (logger != null)
                {
                    Debug.Log("[Logger] TakingOff");
                    logger.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "TakingOff");
                }
                    
            }
        }

        // === (2) 按空白鍵 → 任務開始 ===
        if (droneController != null && droneController.isFlying && !isMissionStarted && Input.GetKeyDown(KeyCode.Space)
            && (CanStartMission == null || CanStartMission()))
        {
            StartPanel.SetActive(true);
            StartCoroutine(HideStartPanelAfterDelay(1.5f));
        }

        // ※ 注意這行會讓後面邏輯不執行，所以空白鍵一定要放在它「之前」
        if (!isMissionStarted || isMissionFinished) return;

        // === 玩家手動降落 ===
        if (!droneController.isFlying && isMissionStarted && !isMissionFinished && !hasShownInputHeldTooLong)
        {
            if (!hasShownLandPanel)
            {
                hasShownLandPanel = true;

                if (logger != null)
                {
                    Debug.Log("[Logger] Landing: PlayerLanding");
                    logger.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "Landing: PlayerLanding");
                }
                StartCoroutine(ShowLandPanel());
            }
        }

        // === 檢查輸入是否過久 ===
        if (droneController.isHeldTooLong && droneController.isFlying && !hasShownInputHeldTooLong)
        {
            hasShownInputHeldTooLong = true;
            droneController.isFlying = false;

            if (logger != null)
            {
                Debug.Log("[Logger] InputHeldTooLong");
                logger.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "Landing: InputHeldTooLong");
            }
            hasShownLandPanel = true;
            StartCoroutine(ShowInputHeldTooLongUI());
        }

        Vector3 pos = FPVcamera.localPosition;
        CheckBoundary(pos);

        if (pos.z >= EndLine)
        {
            StartCoroutine(FinishMissionCoroutine());
        }

        if (allowCameraSwitch && Input.GetKeyDown(KeyCode.C))
            SwitchCamera();
    }


    private IEnumerator HideTakeOffPanelAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        TakeOffPanel.SetActive(false);
    }

    private IEnumerator HideStartPanelAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        StartPanel.SetActive(false);
        StartMission();
    }

    private void StartMission()
    {
        isMissionStarted = true;
        startTime = Time.time;

        if (logger != null && !isRecoredStarted)
        {
            Debug.Log("[Logger] MissionStart");
            logger.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "MissionStart");
            isRecoredStarted = true;
        }
    }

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

        if (logger != null)
        {
            Debug.Log("[Logger] BoundaryCollision");
            logger.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "BoundaryCollision");
        }

        hasShownLandPanel = true;

        yield return new WaitForSeconds(1.5f);
        if (droneController.isFlying)
        {
            droneController.isFlying = false;
            if (logger != null)
            {
                Debug.Log("[Logger] Landing: BoundaryCollision");
                logger.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "Landing: BoundaryCollision");
            }        
        }

        boundaryUI.SetActive(false);
        yield return ShowLandPanel();
    }

    private IEnumerator ShowInputHeldTooLongUI()
    {
        if (!InputHeldTooLongUI.activeSelf)
        {
            InputHeldTooLongUI.SetActive(true);
            yield return new WaitForSeconds(1.5f);
            InputHeldTooLongUI.SetActive(false);
        }
    }

    private IEnumerator ShowLandPanel()
    {
        if (!LandPanel.activeSelf)
        {
            LandPanel.SetActive(true);
            yield return new WaitForSeconds(1.5f);
            LandPanel.SetActive(false);
        }
    }

    private IEnumerator FinishMissionCoroutine()
    {
        if (!isMissionFinished)
        {
            isMissionFinished = true;
            if (droneController.isFlying)
                droneController.isFlying = false;

            HideAllUI();
            Task1FinishedUI.SetActive(true);
            yield return new WaitForSeconds(1.5f);
            Task1FinishedUI.SetActive(false);

            float usedTime = Time.time - startTime;
            Debug.Log(usedTime + " 秒任務完成");

            if (logger != null)
            {
                logger.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "Landing: MissionEnd");
            } 
        }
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
        StartPanel.SetActive(false);
        TakeOffPanel.SetActive(false);
        Task1FinishedUI.SetActive(false);
        LandPanel.SetActive(false);
        InputHeldTooLongUI.SetActive(false);
    }
}
