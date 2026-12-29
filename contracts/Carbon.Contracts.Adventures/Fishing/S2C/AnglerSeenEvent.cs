// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Fishing.S2C;

/// <summary>
/// Server push to those who see a player cast (ADR-153), never to that player: when a line is thrown, when it ends, and,
/// with <see cref="SeenCast.Lying"/>, when somebody comes to see a line that is already out. Nothing answers it.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AnglerSeenEvent : PacketBase<AnglerSeenEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.AnglerSeenEvent;

    /// <summary>The angler.</summary>
    [SerializeOrder(0)]
    public ulong NetworkId { get; set; }

    /// <summary>What is seen of the cast.</summary>
    [SerializeOrder(1)]
    public SeenCast Cast { get; set; }

    /// <summary>Water tile X of the float.</summary>
    [SerializeOrder(2)]
    public int TileX { get; set; }

    /// <summary>Water tile Y of the float.</summary>
    [SerializeOrder(3)]
    public int TileY { get; set; }

    /// <summary>The fish caught; <c>0</c> unless <see cref="Cast"/> is <see cref="SeenCast.Landed"/>.</summary>
    [SerializeOrder(4)]
    public ushort ItemId { get; set; }

    /// <summary>The size of the fish caught, which says how large it is held up; else <see cref="FishSize.None"/>.</summary>
    [SerializeOrder(5)]
    public FishSize Size { get; set; }
}
