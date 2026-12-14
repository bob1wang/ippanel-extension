using System;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace IpPanel.Services;

/// <summary>跨 Page / DockBand 共享的当前地址状态。
/// 除启动取一次与手动 Refresh 外，自动刷新走两条路：网络地址变化（5 秒防抖）触发一次全量探测；
/// PeriodicTimer 每 5 分钟兜底轮询。快照变更后经 <see cref="SnapshotUpdated"/> 通知 UI。
internal sealed class IpState : IDisposable
{
    /// <summary>周期兜底轮询间隔（公网也随这一轮取；代理节点切换不触发本机网络事件，靠这一轮跟上出口变化）。</summary>
    private static readonly TimeSpan PeriodInterval = TimeSpan.FromMinutes(5);

    /// <summary>网络变化事件防抖：抖动期内合并为一次探测。</summary>
    private static readonly TimeSpan NetworkDebounce = TimeSpan.FromSeconds(5);

    private readonly AddressProbe _probe = new();
    private readonly PeriodicTimer _timer;
    private readonly CancellationTokenSource _cts = new();

    private int _refreshing;
    private bool _disposed;
    private Timer? _networkDebounce;

    public IpSnapshot Snapshot { get; private set; }

    /// <summary>快照更新完成（无论成功或部分失败）后触发，订阅方据此重拉列表 / 重绘 Dock。</summary>
    public event Action? SnapshotUpdated;

    public IpState()
    {
        Snapshot = _probe.ProbeAsync(CancellationToken.None).GetAwaiter().GetResult();
        DiagLog.Write($"init snapshot: Local={Snapshot.Local}, Public={Snapshot.Public}, Adapter={Snapshot.AdapterName}, Gateway={Snapshot.Gateway}, Error={Snapshot.Error}");

        NetworkChange.NetworkAddressChanged += OnNetworkChanged;

        _timer = new PeriodicTimer(PeriodInterval);
        _ = RunPeriodicAsync(_cts.Token);
        DiagLog.Write("IpState constructed, periodic loop started");
    }

    public async Task RefreshAsync()
    {
        // 防重入：手动、网络变化、周期三条路并发进来时只跑一轮，其余直接跳过。
        if (Interlocked.Exchange(ref _refreshing, 1) == 1)
        {
            DiagLog.Write("RefreshAsync skipped: already refreshing");
            return;
        }

        DiagLog.Write("RefreshAsync enter");
        try
        {
            var fresh = await _probe.ProbeAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);

            // 单项失败（null）时沿用旧值，避免一次公网抖动把已显示的地址清空。
            Snapshot = new IpSnapshot(
                fresh.Local ?? Snapshot?.Local,
                fresh.Public ?? Snapshot?.Public,
                fresh.AdapterName ?? Snapshot?.AdapterName,
                fresh.Gateway ?? Snapshot?.Gateway,
                fresh.Error);

            DiagLog.Write($"RefreshAsync result: Local={Snapshot.Local}, Public={Snapshot.Public}, Adapter={Snapshot.AdapterName}, Gateway={Snapshot.Gateway}, Error={Snapshot.Error}");
        }
        catch (Exception ex)
        {
            // 探测整体异常时保留旧地址，仅把错误写进 Error 字段，不再静默吞掉。
            Snapshot = new IpSnapshot(
                Snapshot?.Local, Snapshot?.Public, Snapshot?.AdapterName, Snapshot?.Gateway,
                ex.GetType().Name);
            DiagLog.Write($"RefreshAsync exception: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
            DiagLog.Write("RefreshAsync raise SnapshotUpdated");
            SnapshotUpdated?.Invoke();
        }
    }

    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        DiagLog.Write("NetworkAddressChanged received");

        // 网络变化事件会连发，用防抖定时器在安静期后合并触发一次。
        _networkDebounce?.Dispose();
        _networkDebounce = new Timer(_ => { DiagLog.Write("debounce timer firing"); _ = RefreshAsync(); }, null, NetworkDebounce, Timeout.InfiniteTimeSpan);
    }

    private async Task RunPeriodicAsync(CancellationToken ct)
    {
        DiagLog.Write("periodic loop start");
        try
        {
            while (await _timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                DiagLog.Write("periodic tick");
                await RefreshAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            DiagLog.Write("periodic loop cancelled");
            // Dispose 时正常取消，忽略。
        }
        catch (Exception ex)
        {
            DiagLog.Write($"periodic loop died: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        _networkDebounce?.Dispose();
        _cts.Cancel();
        _cts.Dispose();
        _timer.Dispose();
        DiagLog.Write("IpState disposed");
    }
}
