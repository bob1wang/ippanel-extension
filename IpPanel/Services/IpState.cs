using System;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace IpPanel.Services;

/// <summary>跨 Page / DockBand 共享的当前地址状态。
/// 除启动取一次与手动 Refresh 外，自动刷新走两条路：网络地址变化（5 秒防抖）触发一次全量探测；
/// PeriodicTimer 每 15 分钟兜底轮询。快照变更后经 <see cref="SnapshotUpdated"/> 通知 UI。</summary>
internal sealed class IpState : IDisposable
{
    /// <summary>周期兜底轮询间隔（公网也随这一轮取，避免过密打代理）。</summary>
    private static readonly TimeSpan PeriodInterval = TimeSpan.FromMinutes(15);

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

        NetworkChange.NetworkAddressChanged += OnNetworkChanged;

        _timer = new PeriodicTimer(PeriodInterval);
        _ = RunPeriodicAsync(_cts.Token);
    }

    public async Task RefreshAsync()
    {
        // 防重入：手动、网络变化、周期三条路并发进来时只跑一轮，其余直接跳过。
        if (Interlocked.Exchange(ref _refreshing, 1) == 1)
        {
            return;
        }

        try
        {
            Snapshot = await _probe.ProbeAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
        }
        catch (Exception ex)
        {
            // 探测整体异常时保留旧地址，仅把错误写进 Error 字段，不再静默吞掉。
            Snapshot = new IpSnapshot(
                Snapshot?.Local, Snapshot?.Public, Snapshot?.AdapterName, Snapshot?.Gateway,
                ex.GetType().Name);
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
            SnapshotUpdated?.Invoke();
        }
    }

    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        // 网络变化事件会连发，用防抖定时器在安静期后合并触发一次。
        _networkDebounce?.Dispose();
        _networkDebounce = new Timer(_ => _ = RefreshAsync(), null, NetworkDebounce, Timeout.InfiniteTimeSpan);
    }

    private async Task RunPeriodicAsync(CancellationToken ct)
    {
        try
        {
            while (await _timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                await RefreshAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Dispose 时正常取消，忽略。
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
    }
}
