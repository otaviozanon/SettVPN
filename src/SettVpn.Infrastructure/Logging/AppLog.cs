using System.Text;
using SettVpn.Application.Status;

namespace SettVpn.Infrastructure.Logging;

/// <summary>Port of Write-AppLog. Never throws: logging must not break the app.</summary>
public sealed class AppLog
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly object _gate = new();
    private readonly string _path;
    private readonly TimeProvider _time;

    public AppLog(string path, TimeProvider? time = null)
    {
        _path = path;
        _time = time ?? TimeProvider.System;
    }

    public void Write(string message, StatusLevel level = StatusLevel.Info)
    {
        try
        {
            var line = $"{_time.GetLocalNow():yyyy-MM-dd HH:mm:ss} [{Label(level)}] {message}";

            lock (_gate)
            {
                var directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.AppendAllText(_path, line + Environment.NewLine, Utf8NoBom);
            }
        }
        catch (Exception)
        {
            // Logging failure is not fatal, same as Write-AppLog.
        }
    }

    private static string Label(StatusLevel level) => level switch
    {
        StatusLevel.Ok => "OK",
        StatusLevel.Warn => "WARN",
        StatusLevel.Error => "ERROR",
        _ => "INFO",
    };
}
