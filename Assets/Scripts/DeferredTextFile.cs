using System;
using System.IO;
using System.Text;

/// <summary>
/// 先把內容暫存在記憶體，呼叫 Bind(資料夾) 之後才建立檔案並寫入（暫存的內容會一起寫進去）。
/// 用途：session 資料夾要等按空白鍵開始任務、條件確定後才知道放哪裡。
/// </summary>
public sealed class DeferredTextFile : IDisposable
{
    public string FileName { get; }
    public string FilePath { get; private set; }
    public bool IsBound => writer != null;

    private StringBuilder pending = new StringBuilder();
    private StreamWriter writer;
    private bool disposed;

    public DeferredTextFile(string fileName, string header)
    {
        FileName = fileName;
        if (header != null) pending.AppendLine(header);
    }

    public void WriteLine(string line)
    {
        if (disposed) throw new ObjectDisposedException(FileName);
        if (writer != null) writer.WriteLine(line);
        else pending.AppendLine(line);
    }

    public void Bind(string directory)
    {
        if (disposed) throw new ObjectDisposedException(FileName);
        if (writer != null) return;
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, FileName);
        var w = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 65536),
            new UTF8Encoding(false), 65536);
        w.Write(pending.ToString());
        w.Flush();
        pending = null;
        writer = w;
        FilePath = path;
    }

    public void Flush() => writer?.Flush();

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        writer?.Dispose();
        writer = null;
        pending = null;
    }
}
