using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI.Events;


/// <summary>
///     Raised client->server to request compiling and optionally uploading the code.
/// </summary>
[Serializable, NetSerializable]
public sealed class ProgrammerCompileRequest : BoundUserInterfaceMessage
{
    public string Code = string.Empty;

    /// <summary>
    ///     Whether to start the program on the connected computer after uploading it.
    /// </summary>
    public bool RunAfterUpload = true;
}
