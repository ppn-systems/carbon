// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Presence.S2C;

/// <summary>
/// Sent over the stream to every other player who knows <see cref="NetworkId"/> when that player does something with their
/// hands (ADR-135). Nothing answers it, and a lost one harms nothing.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlayerActedEvent : PacketBase<PlayerActedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.PlayerActedEvent;

    /// <summary>Network entity id of the acting player.</summary>
    [SerializeOrder(0)]
    public ulong NetworkId { get; set; }

    /// <summary>What they do.</summary>
    [SerializeOrder(1)]
    public PlayerAct Act { get; set; }

    /// <summary>Item in their hand, 0 for none.</summary>
    [SerializeOrder(2)]
    public ushort ItemId { get; set; }

    /// <summary>World X the act is aimed at.</summary>
    [SerializeOrder(3)]
    public float AimX { get; set; }

    /// <summary>World Y the act is aimed at.</summary>
    [SerializeOrder(4)]
    public float AimY { get; set; }
}
