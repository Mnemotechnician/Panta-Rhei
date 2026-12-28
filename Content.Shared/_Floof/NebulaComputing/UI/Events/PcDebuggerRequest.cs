using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI.Events;


/// <summary>
///     Raised client->server to request a dump of memory and registers starting at the given address.
/// </summary>
[Serializable, NetSerializable]
public sealed class PcDebuggerRequest : BoundUserInterfaceMessage
{
    public const int MaxSize = 256;

    public uint Address;
    public uint Size;
}
