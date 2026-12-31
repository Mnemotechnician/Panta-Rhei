using Content.Shared._Floof.NebulaComputing.UI.NetMessages;
using Robust.Shared.Network;

namespace Content.Client._Floof.NebulaComputing.Systems;

public sealed class ProgrammableComputerHostSystem : EntitySystem
{
    [Dependency] private readonly INetManager _netMan = default!;

    public override void Initialize()
    {
        _netMan.RegisterNetMessage<PcConsoleInputMessage>();
    }
}
