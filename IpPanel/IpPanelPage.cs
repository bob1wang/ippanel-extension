using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using IpPanel.Services;

namespace IpPanel;

internal sealed partial class IpPanelPage : ListPage
{
    private readonly IpState _state;

    public IpPanelPage(IpState state)
    {
        _state = state;
        Id = "com.bob.ippanel.home";
        Title = "IP Panel";
        Name = "Open";
        Icon = new IconInfo("\ue774");

        _state.SnapshotUpdated += OnSnapshotUpdated;
    }

    private void OnSnapshotUpdated()
    {
        DiagLog.Write("Page OnSnapshotUpdated -> RaiseItemsChanged");
        // 快照变更后通知宿主重拉 GetItems()，页面条目就地刷新。
        RaiseItemsChanged();
    }

    public override IListItem[] GetItems()
    {
        var snapshot = _state.Snapshot;
        var gateway = string.IsNullOrEmpty(snapshot.Gateway) ? "—" : snapshot.Gateway;

        return
        [
            new ListItem(new NoOpCommand())
            {
                Title = snapshot.Local ?? "—",
                Subtitle = "内网 IPv4（出口网卡）",
                Icon = new IconInfo("\ue968"),
            },
            new ListItem(new NoOpCommand())
            {
                Title = snapshot.Public ?? "—",
                Subtitle = string.IsNullOrEmpty(snapshot.Error) ? "公网 IPv4（经系统代理）" : $"公网不可用：{snapshot.Error}",
                Icon = new IconInfo("\ue774"),
            },
            new ListItem(new NoOpCommand())
            {
                Title = snapshot.AdapterName ?? "—",
                Subtitle = $"默认网关 {gateway}",
                Icon = new IconInfo("\ue701"),
            },
            new ListItem(new RefreshCommand(_state))
            {
                Title = "Refresh",
                Subtitle = "重新探测内网与公网地址",
                Icon = new IconInfo("\ue72c"),
            },
        ];
    }
}
