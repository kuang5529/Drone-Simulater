using System;
using System.Globalization;
using System.IO;
using System.Text;

// Engine-independent CSV output. Keep wall-clock timestamps and monotonic frame
// timing separate: two rendered frames can share a millisecond timestamp.
public struct CameraPoseSample
{
    public DateTimeOffset Timestamp;
    public double ElapsedSeconds;
    public int Frame;
    public float PositionX, PositionY, PositionZ;
    public float EulerY;                 // 偏航角（度）
    public string ARCondition, MissionPhase;
    public bool IsFlying, CameraAdjusted;
    public int QRSearchSegment;          // 第幾段找 QR（0 = 不在找 QR 期間）
}

public sealed class FlightCsvWriter : IDisposable
{
    public const string TrajectoryHeader = "Timestamp,ElapsedSeconds,Frame,PositionX,PositionY,PositionZ,EulerY,ARCondition,MissionPhase,IsFlying,CameraAdjusted,QRSearchSegment";
    public const string EventHeader = "Timestamp,Classification,Position X,Position Y,Position Z,EulerY,ElapsedMs,MissionPhase,ARCondition";
    public string SessionId { get; private set; }
    public string SessionDirectory { get; private set; }
    public string EventPath { get; private set; }
    public string TrajectoryPath { get; private set; }
    private StreamWriter eventWriter;
    private StreamWriter trajectoryWriter;
    private bool disposed;
    private static readonly char[] QuotedCharacters = { ',', '"', '\r', '\n' };

    public FlightCsvWriter(string baseFolder, DateTimeOffset started)
    {
        // Logs/yyyyMMdd/Session_yyyyMMdd_HHmmss_fff_xxxxxxxx/ : one folder per session
        string session = started.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        SessionId = session;
        SessionDirectory = Path.Combine(baseFolder, started.ToString("yyyyMMdd", CultureInfo.InvariantCulture), "Session_" + session);
        Directory.CreateDirectory(SessionDirectory);
        EventPath = Path.Combine(SessionDirectory, "events.csv");
        TrajectoryPath = Path.Combine(SessionDirectory, "trajectory.csv");
        try
        {
            eventWriter = Open(EventPath);
            trajectoryWriter = Open(TrajectoryPath);
            eventWriter.WriteLine(EventHeader);
            trajectoryWriter.WriteLine(TrajectoryHeader);
            Flush();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static StreamWriter Open(string path)
    {
        return new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write,
            FileShare.Read, 65536), new UTF8Encoding(false), 65536);
    }

    public static string FormatTimestamp(DateTimeOffset value)
        => value.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture);

    public void WriteEvent(DateTimeOffset timestamp, string classification,
        float px, float py, float pz, float eulerY,
        double elapsedMs, string missionPhase, string arCondition)
    {
        CheckOpen();
        eventWriter.WriteLine(FormattableString.Invariant($"{FormatTimestamp(timestamp)},{Escape(classification)},{px:R},{py:R},{pz:R},{eulerY:R},{elapsedMs:F1},{Escape(missionPhase)},{Escape(arCondition)}"));
    }

    public static string EscapeCsv(string value) => Escape(value);

    public void WritePose(CameraPoseSample s)
    {
        CheckOpen();
        trajectoryWriter.WriteLine(FormattableString.Invariant($"{FormatTimestamp(s.Timestamp)},{s.ElapsedSeconds:R},{s.Frame},{s.PositionX:R},{s.PositionY:R},{s.PositionZ:R},{s.EulerY:R},{Escape(s.ARCondition)},{Escape(s.MissionPhase)},{(s.IsFlying ? 1 : 0)},{(s.CameraAdjusted ? 1 : 0)},{s.QRSearchSegment}"));
    }

    private static string Escape(string value)
    {
        value = value ?? "";
        return value.IndexOfAny(QuotedCharacters) < 0
            ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public void Flush()
    {
        CheckOpen();
        eventWriter?.Flush();
        trajectoryWriter?.Flush();
    }

    private void CheckOpen()
    {
        if (disposed) throw new ObjectDisposedException(nameof(FlightCsvWriter));
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { eventWriter?.Dispose(); }
        finally { trajectoryWriter?.Dispose(); }
    }
}
