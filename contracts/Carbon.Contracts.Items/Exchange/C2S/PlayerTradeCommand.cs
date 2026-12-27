// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.C2S;

/// <summary>
/// Client presses Lock, Unlock, Confirm or Cancel in the trade window (ADR-059). Lock and Confirm name the revision the
/// window showed, so an offer changed at the last moment is never locked or confirmed blind.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlayerTradeCommand : PacketBase<PlayerTradeCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.PlayerTradeCommand;

    /// <summary>The trade.</summary>
    [SerializeOrder(0)]
    public uint SessionId { get; set; }

    /// <summary>The button.</summary>
    [SerializeOrder(1)]
    public PlayerTradeAction Action { get; set; }

    /// <summary>The offer revision the window showed (checked by Lock and Confirm).</summary>
    [SerializeOrder(2)]
    public uint Revision { get; set; }
}
