using Microsoft.CommandPalette.Extensions.Toolkit;
using IpPanel.Services;

namespace IpPanel;

internal sealed partial class RefreshCommand : InvokableCommand
{
    private readonly IpState _state;

    public RefreshCommand(IpState state)
    {
        _state = state;
        Id = "com.bob.ippanel.refresh";
        Name = "Refresh IP addresses";
        Icon = new IconInfo("\ue72c");
    }

    public override CommandResult Invoke()
    {
        _ = _state.RefreshAsync();
        return CommandResult.KeepOpen();
    }
}
