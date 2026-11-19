using UnityEngine;

public class TPVCameraFollower : MonoBehaviour
{
    public Transform target;       // 無人機
    public Vector3 fixedPosition;  // 相機固定的 X 和 Y
    public float followSpeed = 5f; // 跟隨平滑度
    public float zOffset = -1.2f; // 相機 Z 軸偏移量

    void Start()
    {
        if (fixedPosition == Vector3.zero)
            fixedPosition = transform.position;  // 沒設定時使用現有位置
        transform.position = fixedPosition;
    }


    void LateUpdate()
    {
        if (target == null) return;

        // 只沿前後方向跟隨（假設 Z 軸是前後）
        Vector3 newPos = new Vector3(
            fixedPosition.x,
            fixedPosition.y,
            Mathf.Lerp(transform.position.z, target.position.z + zOffset, followSpeed * Time.deltaTime)
        );

        transform.position = newPos;
    }
}

//using System;
//using System.Collections;
//using System.IO;
//using UnityEngine;
//using UnityEngine.InputSystem;
//using UnityEngine.SceneManagement;

//public class TPVCameraFollower : MonoBehaviour
//{
//    public Transform FPVcamera;
//    public Transform TPVcamera;

//    private Vector3 initPosition;

//    private Vector3 FPVcamera_origin;
//    //private Vector3 TPVAR_offet = new Vector3(0f, 0.03f, 0f); // 讓AR準確疊到iphone上(單位公尺)

//    private Vector3 telloLocalPosition;
//    private Quaternion telloLocalRotation;

//    public bool isStartEX = false;
//    public bool hasGottenOrigin = false;
//    private bool hasGottenMarkerPosition = false;
//    public bool isOutOfLeft = false;
//    public bool isOutOfRight = false;
//    public bool isOutOfUp = false;
//    public bool isOutOfForward = false;
//    public bool isOutOfBackward = false;
//    public bool isValuesAbnormal = false;

//    tello tracker
//    public TelloTracker TelloTracker;
//    public TelloController Tellocontroller;
//    public OutofRangeLogger OutofRangeLogger;
//    //public SignManager SignManager;
//    public SliderControl SliderControl;

//    // 安全範圍限制
//    private float minX = -1.1f;
//    private float maxX = 1.1f;
//    private float maxY = 2.5f;
//    private float minZ = -1.0f;
//    private float maxZ = 5.0f;

//    // task1 終點線
//    private float EndLine = 4.2f;

//    // 取 scene 名稱
//    public string sceneName;

//    // TPV 攝影機觸發機制
//    private float TPVcamera_y = 2.46f; // TPV 攝影機的 Y 座標
//    private float TPVcamera_z = -0.9f; // TPV 攝影機的初始 Z 座標
//    public float timestamp; // 時間戳記
//    private float lastSliderPosition = -1; // 上次滑桿位置，用於防抖
//    private float debounceTime = 0.5f; // 防抖時間間隔（秒），縮短以提升響應
//    private float lastMoveTime = 0f; // 上次移動指令的時間
//    private float[] zPositionHistory = new float[3]; // 儲存最近 5 幀的 Z 位置
//    private float[] zTimeHistory = new float[3]; // 儲存最近 5 幀的時間
//    private int historyIndex = 0; // 歷史數據索引
//    private bool isHistoryInitialized = false; // 是否已初始化歷史數據
//    private float minPredictionTime = 0.01f; // 最小預測時間（秒）
//    private float maxPredictionTime = 0.08f; // 最大預測時間（秒）

//    // 查找表：目標點（公尺）和滑桿寄存器值（3800 對應 0mm，0 對應 3800mm）
//    private readonly float[] targetPoints = new float[39]; // 0.0m 到 3.8m，每 0.1m 一個點
//    private readonly ushort[] sliderValues = new ushort[39]; // 對應滑桿寄存器值，每 100mm 一個值
//    private float startTime = 0f; // 記錄啟動時間

//    void Start()
//    {
//        timestamp = Time.time; // 初始化時間戳
//        Debug.Log("FPVcamera.forward: " + FPVcamera.forward); // 輸出 FPV 攝影機的前向向量
//        sceneName = SceneManager.GetActiveScene().name; // 獲取當前場景名稱
//        Debug.Log("sceneName: " + sceneName); // 輸出場景名稱

//        Debug.Log("For positioning, FPVcamera.position(m): " + FPVcamera.position); // 輸出 FPV 攝影機位置
//        Debug.Log("For Positioning, TPVcamera.position(m): " + TPVcamera.position); // 輸出 TPV 攝影機位置

//        // 初始化查找表
//        for (int i = 0; i < targetPoints.Length; i++)
//        {
//            targetPoints[i] = i * 0.1f; // 0.0m, 0.1m, ..., 3.8m
//            sliderValues[i] = (ushort)(3800 - i * 100); // 3800, 3700, ..., 0
//        }

//        // 初始化歷史數據陣列
//        for (int i = 0; i < zPositionHistory.Length; i++)
//        {
//            zPositionHistory[i] = 0f;
//            zTimeHistory[i] = Time.time;
//        }
//    }

//    void Update()
//    {
//        timestamp = Time.time; // 更新時間戳

//        // 當按下數字鍵盤 "+" 時，記錄標記位置
//        if (Keyboard.current.numpadPlusKey.wasPressedThisFrame)
//        {
//            Debug.Log("add marker pos in csv"); // 輸出記錄標記位置的訊息
//            // SignManager.getMarkerPosition(FPVcamera.position); // 記錄當前 FPV 攝影機位置
//        }

//        // 當無人機高度達到 8 且尚未獲取初始位置時，執行一次初始位置獲取
//        if (FPVcamera.position.z == 8 && !hasGottenOrigin)
//        {
//            getOrigin(); // 獲取初始位置
//            hasGottenOrigin = true; // 標記已獲取初始位置
//        }

//        // 如果已獲取初始位置，更新無人機的變換和滑桿位置
//        if (hasGottenOrigin)
//        {
//            //TelloTracker.getTelloTansform(FPVcamera.position, FPVcamera.rotation); // 更新無人機位置和旋轉
//            UpdateSliderPosition(); // 更新滑桿位置（包含預測控制）
//        }
//    }

//    // 獲取無人機和攝影機的初始位置
//    private void getOrigin()
//    {
//        initPosition = new Vector3(FPVcamera.position); // 設置無人機初始位置
//        Debug.Log("initPosition: " + initPosition); // 輸出初始位置
//        FPVcamera_origin = FPVcamera.position; // 記錄 FPV 攝影機的初始位置
//        zPositionHistory[0] = FPVcamera.position.z; // 初始化 Z 位置歷史
//        zTimeHistory[0] = Time.time; // 初始化時間歷史
//        startTime = Time.time; // 記錄啟動時間
//        isHistoryInitialized = true; // 標記歷史數據已初始化
//    }

//    // 移動無人機的攝影機位置和旋轉
//    public void MoveTelloCamera()
//    {
//        telloLocalPosition = new Vector3(Tello.state.posY, -Tello.state.posZ, Tello.state.posX); // 計算無人機本地位置
//        telloLocalRotation = new Quaternion(
//            Tello.state.quatY, // Tello Y → Unity X
//            Tello.state.quatZ, // Tello -Z → Unity Y
//            Tello.state.quatX, // Tello X → Unity Z
//            Tello.state.quatW  // W 保持不變
//        );

//        // 更新 FPV 攝影機的位置和旋轉
//        FPVcamera.position = FPVcamera_origin + telloLocalPosition - initPosition; //FPV世界座標= FPV初始 + (無人機偏移)
//        FPVcamera.rotation = telloLocalRotation;
//    }

//    // 當無人機進入平面時觸發滑桿移動
//    void OnTriggerEnter(Collider other)
//    {
//        if (other.CompareTag("Plane") && Time.time - lastMoveTime >= debounceTime)
//        {
//            UpdateSliderPosition(); // 更新滑桿位置
//        }
//    }

//    // 當無人機停留在平面內時，確保滑桿位置正確
//    void OnTriggerStay(Collider other)
//    {
//        if (other.CompareTag("Plane") && Time.time - lastMoveTime >= debounceTime)
//        {
//            UpdateSliderPosition(); // 更新滑桿位置
//        }
//    }

//    // 預測未來 Z 位置，使用加權移動平均平滑速度
//    private float PredictZPosition()
//    {
//        float currentZ = FPVcamera.position.z; // 當前 Z 位置
//        float currentTime = Time.time; // 當前時間

//        // 更新歷史數據
//        zPositionHistory[historyIndex] = currentZ;
//        zTimeHistory[historyIndex] = currentTime;
//        historyIndex = (historyIndex + 1) % zPositionHistory.Length; // 循環更新索引
//        if (!isHistoryInitialized && historyIndex == 0)
//        {
//            isHistoryInitialized = true; // 標記歷史數據已填滿
//        }

//        // 計算加權平均速度
//        float weightedVelocity = 0f;
//        float totalWeight = 0f;
//        int validCount = isHistoryInitialized ? zPositionHistory.Length : historyIndex;
//        if (validCount > 1) // 至少需要 2 個數據點計算速度
//        {
//            for (int i = 0; i < validCount - 1; i++)
//            {
//                int index = (historyIndex - 1 - i + zPositionHistory.Length) % zPositionHistory.Length;
//                int prevIndex = (index - 1 + zPositionHistory.Length) % zPositionHistory.Length;
//                float deltaZ = zPositionHistory[index] - zPositionHistory[prevIndex];
//                float deltaTime = zTimeHistory[index] - zTimeHistory[prevIndex];
//                float weight = 1f / (i + 0.5f); // 越近的數據權重越高
//                if (deltaTime > 0)
//                {
//                    weightedVelocity += (deltaZ / deltaTime) * weight;
//                    totalWeight += weight;
//                }
//            }
//        }

//        float zVelocity = totalWeight > 0 ? weightedVelocity / totalWeight : 0f; // 加權平均速度
//        zVelocity = Mathf.Clamp(zVelocity, -3f, 3f); // 限制速度範圍，避免異常值

//        // 根據速度動態調整預測時間
//        float speed = Mathf.Abs(zVelocity);
//        float predictionTime = (Time.time - startTime < 1f) ? 0.01f : Mathf.Lerp(maxPredictionTime, minPredictionTime, speed / 3f);

//        // 預測未來 Z 位置
//        float predictedZ = currentZ + zVelocity * predictionTime;

//        return predictedZ;
//    }

//    // 更新滑桿位置，基於預測的 Z 位置選擇最近的目標點
//    // 更新滑桿位置，基於預測的 Z 位置選擇最近的目標點
//    private void UpdateSliderPosition()
//    {
//        if (Time.time - lastMoveTime < debounceTime) return; // 防抖：限制更新頻率

//        float predictedZ = PredictZPosition(); // 預測未來 Z 位置
//        float currentZ = FPVcamera.position.z; // 當前 Z 位置
//        float targetZ = predictedZ; // 使用預測位置作為目標

//        // 若預測 Z 小於 0mm，設置為滑桿初始位置（3800）
//        if (targetZ < 0f)
//        {
//            if (Mathf.Abs(lastSliderPosition - 3800) > 0.1f)
//            {
//                lastSliderPosition = 3800;
//                lastMoveTime = Time.time;
//                SliderControl.MoveToPosition(3800); // 移動到 0mm
//                float tpvZ = TPVcamera_z; // TPV 攝影機保持初始 Z 位置
//                TPVcamera.position = new Vector3(0, TPVcamera_y, tpvZ);
//                Debug.Log($"[{timestamp:F2}] Z<0，滑桿移動到 3800，TPV 攝影機 Z={tpvZ}");
//            }
//            return;
//        }

//        // 若預測 Z 超過 3.8m，設置為滑桿末端位置（0）
//        if (targetZ > 3.8f)
//        {
//            if (Mathf.Abs(lastSliderPosition - 0) > 0.1f)
//            {
//                lastSliderPosition = 0;
//                lastMoveTime = Time.time;
//                SliderControl.MoveToPosition(0); // 移動到 3800mm
//                float tpvZ = TPVcamera_z + 3.8f; // TPV 攝影機移動到最大 Z
//                TPVcamera.position = new Vector3(0, TPVcamera_y, tpvZ);
//                Debug.Log($"[{timestamp:F2}] Z>3.8，滑桿移動到 0，TPV 攝影機 Z={tpvZ}");
//            }
//            return;
//        }

//        // 找到當前 Z 位置的最近目標點
//        float currentClosestZ = targetPoints[0];
//        int currentClosestIndex = 0;
//        for (int i = 1; i < targetPoints.Length; i++)
//        {
//            if (Mathf.Abs(targetPoints[i] - currentZ) < Mathf.Abs(currentClosestZ - currentZ))
//            {
//                currentClosestZ = targetPoints[i];
//                currentClosestIndex = i;
//            }
//        }

//        // 找到預測 Z 位置的最近目標點
//        float closestZ = targetPoints[0];
//        int closestIndex = 0;
//        for (int i = 1; i < targetPoints.Length; i++)
//        {
//            if (Mathf.Abs(targetPoints[i] - targetZ) < Mathf.Abs(closestZ - targetZ))
//            {
//                closestZ = targetPoints[i];
//                closestIndex = i;
//            }
//        }

//        // 限制目標點選擇，避免超調（最多移動 ±2 個目標點，即 ±0.2m）
//        int maxIndexDelta = 2; // 最大允許的索引變化
//        if (Mathf.Abs(closestIndex - currentClosestIndex) > maxIndexDelta)
//        {
//            closestIndex = currentClosestIndex + Mathf.Clamp(closestIndex - currentClosestIndex, -maxIndexDelta, maxIndexDelta);
//            closestZ = targetPoints[closestIndex];
//        }

//        ushort targetSliderValue = sliderValues[closestIndex]; // 獲取對應的滑桿寄存器值
//        if (Mathf.Abs(targetSliderValue - lastSliderPosition) > 0.1f) // 防抖：僅當位置變化顯著時更新
//        {
//            lastSliderPosition = targetSliderValue; // 更新上次滑桿位置
//            lastMoveTime = Time.time; // 更新上次移動時間
//            SliderControl.MoveToPosition(targetSliderValue); // 移動滑桿
//            float tpvZ = TPVcamera_z + closestZ; // 計算 TPV 攝影機的 Z 位置
//            TPVcamera.position = new Vector3(0, TPVcamera_y, tpvZ); // 更新 TPV 攝影機位置
//            Debug.Log($"[{timestamp:F2}] 滑桿移動到 {targetSliderValue}，對應 Z={closestZ:F2}，預測 Z={targetZ:F2}，當前 Z={currentZ:F2}，TPV 攝影機 Z={tpvZ:F2}");
//        }
//    }
//}
