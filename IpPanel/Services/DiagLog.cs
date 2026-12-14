using System;
using System.IO;

namespace IpPanel.Services;

/// <summary>临时诊断日志：追加写到 %TEMP%\ippanel.log，用于定位后台定时/探测/通知链路。
/// 出问题排查完可移除。</summary>
internal static class DiagLog
{
    private static readonly object _gate = new();
    private static readonly string _logPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ippanel.log");

    public static void Write(string message)
    {
        try
        {
            lock (_gate)
            {
                var line = $"{DateTime.Now:HH:mm:ss.fff} [thr {Environment.CurrentManagedThreadId}] {message}";
                File.AppendAllText(_logPath, line + Environment.NewLine);
            }
        }
        catch
        {
            // 诊断日志本身失败不影响扩展运行。
        }
    }
}
