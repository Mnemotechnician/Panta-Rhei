using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Floof.NebulaComputing.UI.NetMessages;


/// <summary>
///     Sent client->server when the user presses a key while console input capture is enabled.
/// </summary>
/// <remarks>A NetMessage is used mainly to lower input latency and slightly save on network performance.</remarks>
[Serializable, NetSerializable]
public sealed class PcConsoleInputMessage : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;
    public override NetDeliveryMethod DeliveryMethod => NetDeliveryMethod.ReliableOrdered;

    public NetEntity Computer;
    public RawKeyStroke KeyCode;

    public PcConsoleInputMessage() {}

    public PcConsoleInputMessage(NetEntity computer, RawKeyStroke keyCode)
    {
        Computer = computer;
        KeyCode = keyCode;
    }


    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Computer = buffer.ReadNetEntity();
        KeyCode = RawKeyStroke.FromScanCode(buffer.ReadInt32());
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(Computer);
        buffer.Write(KeyCode.EffectiveScanCode);
    }
}
