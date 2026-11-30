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

    private bool EnsureSession()
    {
        if (recordingFailed) return false;
        if (writer != null) return true;
        try
        {
            string outputPath = Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", baseFolderPath)
            );

            writer = new FlightCsvWriter(outputPath, DateTimeOffset.Now);
            sessionStart = Time.realtimeSinceStartupAsDouble;
            nextFlush = sessionStart + flushIntervalSeconds;
            lastRecordedFrame = -1;
            Debug.Log("Event CSV: " + writer.EventPath + "\nFPV trajectory CSV: " + writer.TrajectoryPath, this);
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
            Quaternion q = FPVcamera.rotation;
            Vector3 e = FPVcamera.eulerAngles;
            double now = Time.realtimeSinceStartupAsDouble;
            writer.WritePose(new CameraPoseSample
            {
                Timestamp = DateTimeOffset.Now,
                ElapsedSeconds = now - sessionStart,
                Frame = Time.frameCount,
                PositionX = p.x, PositionY = p.y, PositionZ = p.z,
                RotationX = q.x, RotationY = q.y, RotationZ = q.z, RotationW = q.w,
                EulerX = e.x, EulerY = e.y, EulerZ = e.z,
                ARCondition = conditionController ? conditionController.CurrentCondition.ToString() : "Practice",
                MissionPhase = !mission ? "Practice" : mission.IsMissionFinished ? "Finished" : mission.IsMissionStarted ? "Running" : "BeforeStart",
                IsFlying = droneController && droneController.isFlying,
                CameraAdjusted = geometryGuard && geometryGuard.WasAdjusted
            });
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
            writer.WriteEvent(DateTimeOffset.Now, classification, position.x, position.y,
                position.z, rotation.x, rotation.y, rotation.z, rotation.w);
            // Events are infrequent: make them available immediately.
            writer.Flush();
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
