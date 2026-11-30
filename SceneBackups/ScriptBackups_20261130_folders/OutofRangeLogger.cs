using System;
using System.IO;
using UnityEngine;

// After FPVCameraFollower (0), CameraGeometryGuard (500), and AR condition UI (1000).
// LateUpdate records the final camera pose once per rendered frame, not a physics tick.
[DefaultExecutionOrder(2000)]
public class OutofRangeLogger : MonoBehaviour
{
    [SerializeField] private string baseFolderPath = "Logs";
    public Transform FPVcamera;
    public DroneController droneController;
    public Main mission;
    public ARConditionController conditionController;
    public CameraGeometryGuard geometryGuard;
    [Min(0.1f)] public float flushIntervalSeconds = 1f;

    public string EventFilePath => writer?.EventPath;
    public string TrajectoryFilePath => writer?.TrajectoryPath;
    public string SessionDirectory => writer?.SessionDirectory;
    public string SessionId => writer?.SessionId;
    public double SessionStartRealtime => sessionStart;
    public DateTimeOffset SessionStartTime { get; private set; }
    public bool HasSession => writer != null;
    /// <summary>目前第幾段找 QR（0 = 不在找 QR 期間），由 SessionMetricsRecorder 設定，寫入 trajectory.csv。</summary>
    public int QRSearchSegment { get; set; }
    public double ElapsedMs => (Time.realtimeSinceStartupAsDouble - sessionStart) * 1000.0;

    /// <summary>每記一筆軌跡（每個 render frame）觸發一次。</summary>
    public event Action<CameraPoseSample> PoseRecorded;
    /// <summary>每寫一筆事件觸發一次：(classification, elapsedMs)。</summary>
    public event Action<string, double> EventLogged;
    /// <summary>Session 檔案即將關閉前觸發（讓其他紀錄元件先收尾）。</summary>
    public event Action SessionClosing;
    private FlightCsvWriter writer;
    private double sessionStart;
    private double nextFlush;
    private int lastRecordedFrame = -1;
    private bool recordingFailed;

    private void Start()
    {
        if (!FPVcamera)
        {
            Debug.LogError("FPV trajectory recording requires an assigned FPV camera Transform.", this);
            recordingFailed = true;
            return;
        }
        EnsureSession();
    }

    public bool TryEnsureSession() => EnsureSession();

    public string CurrentMissionPhase =>
        !mission ? "Practice" : mission.IsMissionFinished ? "Finished" : mission.IsMissionStarted ? "Running" : "BeforeStart";
    public string CurrentARCondition =>
        conditionController ? conditionController.CurrentCondition.ToString() : "Practice";

    private bool EnsureSession()
    {
        if (recordingFailed) return false;
        if (writer != null) return true;
        try
        {
            string outputPath = Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", baseFolderPath)
            );

            SessionStartTime = DateTimeOffset.Now;
            writer = new FlightCsvWriter(outputPath, SessionStartTime);
            sessionStart = Time.realtimeSinceStartupAsDouble;
            nextFlush = sessionStart + flushIntervalSeconds;
            lastRecordedFrame = -1;
            Debug.Log("Session folder: " + writer.SessionDirectory, this);
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
        {
            Fail(e);
            return false;
        }
    }

    private void LateUpdate()
    {
        if (!FPVcamera || !EnsureSession() || lastRecordedFrame == Time.frameCount) return;
        try
        {
            Vector3 p = FPVcamera.position;
            float yaw = FPVcamera.eulerAngles.y;
            double now = Time.realtimeSinceStartupAsDouble;
            var sample = new CameraPoseSample
            {
                Timestamp = DateTimeOffset.Now,
                ElapsedSeconds = now - sessionStart,
                Frame = Time.frameCount,
                PositionX = p.x, PositionY = p.y, PositionZ = p.z,
                EulerY = yaw,
                ARCondition = CurrentARCondition,
                MissionPhase = CurrentMissionPhase,
                IsFlying = droneController && droneController.isFlying,
                CameraAdjusted = geometryGuard && geometryGuard.WasAdjusted,
                QRSearchSegment = QRSearchSegment
            };
            writer.WritePose(sample);
            PoseRecorded?.Invoke(sample);
            lastRecordedFrame = Time.frameCount;
            if (now >= nextFlush)
            {
                writer.Flush();
                nextFlush = now + Mathf.Max(0.1f, flushIntervalSeconds);
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Fail(e);
        }
    }

    // Keep the existing event API so mission and proximity events remain compatible.
    public void LogPositionAndRotation(Vector3 position, Quaternion rotation, string classification)
    {
        if (!isActiveAndEnabled || !EnsureSession()) return;
        try
        {
            double elapsedMs = ElapsedMs;
            writer.WriteEvent(DateTimeOffset.Now, classification, position.x, position.y,
                position.z, rotation.eulerAngles.y,
                elapsedMs, CurrentMissionPhase, CurrentARCondition);
            // Events are infrequent: make them available immediately.
            writer.Flush();
            EventLogged?.Invoke(classification, elapsedMs);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Fail(e);
        }
    }

    private void Flush()
    {
        if (writer == null) return;
        try { writer.Flush(); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Fail(e); }
    }

    private void Fail(Exception error)
    {
        recordingFailed = true;
        Debug.LogError("Flight recording stopped: " + error.Message, this);
        CloseSession();
    }

    private void CloseSession()
    {
        if (writer != null)
        {
            try { SessionClosing?.Invoke(); }
            catch (Exception e) { Debug.LogException(e, this); }
        }
        FlightCsvWriter closing = writer;
        writer = null;
        if (closing == null) return;
        try { closing.Dispose(); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        { Debug.LogError("Could not finish flushing flight recording: " + e.Message, this); }
    }

    private void OnApplicationPause(bool paused) { if (paused) Flush(); }
    private void OnApplicationFocus(bool focused) { if (!focused) Flush(); }
    private void OnDisable() => CloseSession();
    private void OnApplicationQuit() => CloseSession();
    private void OnDestroy() => CloseSession();
}
