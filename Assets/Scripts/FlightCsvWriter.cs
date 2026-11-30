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
    /// <summary>資料夾決定前為 null（內容先暫存在記憶體）。</summary>
    public string SessionDirectory { get; private set; }
    public bool IsBound => SessionDirectory != null;
    public string EventPath => events.FilePath;
    public string TrajectoryPath => trajectory.FilePath;
    private readonly DeferredTextFile events;
    private readonly DeferredTextFile trajectory;
    private bool disposed;
    private static readonly char[] QuotedCharacters = { ',', '"', '\r', '\n' };

    public FlightCsvWriter(DateTimeOffset started)
    {
        SessionId = started.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        events = new DeferredTextFile("events.csv", EventHeader);
        trajectory = new DeferredTextFile("trajectory.csv", TrajectoryHeader);
    }

    /// <summary>決定 session 資料夾：建立資料夾與檔案，並寫入目前為止暫存的內容。</summary>
    public void Bind(string directory)
    {
        CheckOpen();
        if (IsBound) return;
        Directory.CreateDirectory(directory);
        events.Bind(directory);
        trajectory.Bind(directory);
        SessionDirectory = directory;
    }

    public static string FormatTimestamp(DateTimeOffset value)
        => value.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture);

    public void WriteEvent(DateTimeOffset timestamp, string classification,
        float px, float py, float pz, float eulerY,
        double elapsedMs, string missionPhase, string arCondition)
    {
        CheckOpen();
        events.WriteLine(FormattableString.Invariant($"{FormatTimestamp(timestamp)},{Escape(classification)},{px:R},{py:R},{pz:R},{eulerY:R},{elapsedMs:F1},{Escape(missionPhase)},{Escape(arCondition)}"));
    }

    public static string EscapeCsv(string value) => Escape(value);

    public void WritePose(CameraPoseSample s)
    {
        CheckOpen();
        trajectory.WriteLine(FormattableString.Invariant($"{FormatTimestamp(s.Timestamp)},{s.ElapsedSeconds:R},{s.Frame},{s.PositionX:R},{s.PositionY:R},{s.PositionZ:R},{s.EulerY:R},{Escape(s.ARCondition)},{Escape(s.MissionPhase)},{(s.IsFlying ? 1 : 0)},{(s.CameraAdjusted ? 1 : 0)},{s.QRSearchSegment}"));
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
        events.Flush();
        trajectory.Flush();
    }

    private void CheckOpen()
    {
        if (disposed) throw new ObjectDisposedException(nameof(FlightCsvWriter));
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { events.Dispose(); }
        finally { trajectory.Dispose(); }
    }
}
