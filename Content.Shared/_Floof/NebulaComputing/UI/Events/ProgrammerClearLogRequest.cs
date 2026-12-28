using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI.Events;


/// <summary>
///     Raised client->server to clear the compilation log.
/// </summary>
[Serializable, NetSerializable]
public sealed class ProgrammerClearLogRequest : BoundUserInterfaceMessage;
