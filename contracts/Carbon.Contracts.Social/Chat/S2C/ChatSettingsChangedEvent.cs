// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Chat.S2C;

/// <summary>
/// Chat settings the client needs before sending (ADR-058), sent when the player enters the world: the diamond fee of
/// one World line, which the panel shows next to the input. The server charges the fee itself; this is display only.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChatSettingsChangedEvent : PacketBase<ChatSettingsChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.ChatSettingsChangedEvent;

    /// <summary>Diamonds charged per World line (0 = free).</summary>
    [SerializeOrder(0)]
    public ushort WorldFeeDiamonds { get; set; }
}
