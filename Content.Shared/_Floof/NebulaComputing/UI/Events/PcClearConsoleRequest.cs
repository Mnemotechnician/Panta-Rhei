using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI.Events;


/// <summary>
///     Raised client->server to clear the computer's console output.
/// </summary>
[Serializable, NetSerializable]
public sealed class PcClearConsoleRequest : BoundUserInterfaceMessage;
