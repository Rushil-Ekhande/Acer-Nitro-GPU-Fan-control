using System.IO;
using System.Text;

namespace NitroFanControl.App.Services;

public sealed class ActivityLog
{
    private readonly string _logPath;
    private readonly object _syncLock = new();

    public ActivityLog()
    {
        string directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NitroFanControl");

        Directory.CreateDirectory(directory);
        _logPath = Path.Combine(directory, "session.log");
    }

    public event Action<string>? EntryAdded;

    public string LogPath => _logPath;

    public void Write(string message)
    {
        string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";

        lock (_syncLock)
        {
            File.AppendAllText(_logPath, line + Environment.NewLine, Encoding.UTF8);
        }

        EntryAdded?.Invoke(line);
    }
}