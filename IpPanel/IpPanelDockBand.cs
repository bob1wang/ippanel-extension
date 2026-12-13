using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using IpPanel.Services;

namespace IpPanel;

internal sealed partial class IpPanelDockBand : WrappedDockItem
{
    private readonly IpState _state;

    public IpPanelDockBand(IpState state)
        : base(Array.Empty<IListItem>(), "com.bob.ippanel.dockBand", "IP Panel")
    {
        _state = state;
        Icon = new IconInfo("\ue774");
        Items = BuildItems(state);

        _state.SnapshotUpdated += OnSnapshotUpdated;
    }

    private void OnSnapshotUpdated()
    {
        // 重设 Items，setter 内部对比列表并 RaiseItemsChanged，Dock 就地刷新。
        Items = BuildItems(_state);
    }

    private static IListItem[] BuildItems(IpState state)
    {
        var snapshot = state.Snapshot;
        var gateway = string.IsNullOrEmpty(snapshot.Gateway) ? "—" : snapshot.Gateway;

        return
        [
            new ListItem(new NoOpCommand())
            {
                Title = snapshot.Local ?? "—",
                Subtitle = "Local",
            },
            new ListItem(new NoOpCommand())
            {
                Title = snapshot.Public ?? "—",
                Subtitle = "Public",
            },
            new ListItem(new NoOpCommand())
            {
                Title = snapshot.AdapterName ?? "—",
                Subtitle = $"网关 {gateway}",
            },
        ];
    }
}
