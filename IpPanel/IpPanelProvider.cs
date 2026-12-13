using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using IpPanel.Services;

namespace IpPanel;

public sealed partial class IpPanelProvider : CommandProvider
{
    private readonly IpState _state = new();

    private readonly IpPanelPage _page;

    private readonly IpPanelDockBand _dockBand;

    private readonly ICommandItem[] _commands;

    public IpPanelProvider()
    {
        DisplayName = "IP Panel";
        Id = "com.bob.ippanel.home";
        Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");

        _page = new IpPanelPage(_state);
        _dockBand = new IpPanelDockBand(_state);

        _commands =
        [
            new CommandItem(_page)
            {
                Title = DisplayName,
                Icon = Icon,
            },
        ];
    }

    public override ICommandItem[] TopLevelCommands()
    {
        return _commands;
    }

    public override ICommandItem[]? GetDockBands()
    {
        return [_dockBand];
    }

    public override void Dispose()
    {
        _state.Dispose();
        base.Dispose();
    }
}
