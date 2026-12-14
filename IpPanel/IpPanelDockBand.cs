using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using IpPanel.Services;

namespace IpPanel;

internal sealed partial class IpPanelDockBand : WrappedDockItem
{
    private readonly IpState _state;
    private readonly object _gate = new();

    // 三条条目对象一次性建好、长期复用；刷新只改 Title/Subtitle 文本，
    // 不再每次 new 一批条目重排内部列表，避免后台线程对非线程安全的内部 List
    // 做移除/插入与宿主读取产生并发竞态。
    private readonly ListItem _localItem;
    private readonly ListItem _publicItem;
    private readonly ListItem _adapterItem;

    public IpPanelDockBand(IpState state)
        : base(Array.Empty<IListItem>(), "com.bob.ippanel.dockBand", "IP Panel")
    {
        _state = state;
        Icon = new IconInfo("\ue774");

        _localItem = new ListItem(new NoOpCommand()) { Subtitle = "Local" };
        _publicItem = new ListItem(new NoOpCommand()) { Subtitle = "Public" };
        _adapterItem = new ListItem(new NoOpCommand());

        Items = [_localItem, _publicItem, _adapterItem];
        ApplySnapshot();

        _state.SnapshotUpdated += OnSnapshotUpdated;
    }

    private void OnSnapshotUpdated()
    {
        ApplySnapshot();
    }

    private void ApplySnapshot()
    {
        lock (_gate)
        {
            var snapshot = _state.Snapshot;
            var gateway = string.IsNullOrEmpty(snapshot.Gateway) ? "—" : snapshot.Gateway;

            _localItem.Title = snapshot.Local ?? "—";
            _publicItem.Title = snapshot.Public ?? "—";
            _adapterItem.Title = snapshot.AdapterName ?? "—";
            _adapterItem.Subtitle = $"网关 {gateway}";
            DiagLog.Write($"DockBand apply: Local={_localItem.Title}, Public={_publicItem.Title}, Adapter={_adapterItem.Title}");
        }
    }
}
