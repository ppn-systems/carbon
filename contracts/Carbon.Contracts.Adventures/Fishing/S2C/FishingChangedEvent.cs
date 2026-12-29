// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Fishing.S2C;

/// <summary>
/// Server push about the owner's own cast (ADR-083 D2): sent when it is accepted, when a fish bites and when it ends.
/// It never carries the wait or the species before the fish is caught.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FishingChangedEvent : PacketBase<FishingChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.FishingChangedEvent;

    /// <summary>State of the cast.</summary>
    [SerializeOrder(0)]
    public FishingPhase Phase { get; set; }

    /// <summary>Water tile X of the float.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>Water tile Y of the float.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }

    /// <summary>The fish or rubbish caught; <c>0</c> unless <see cref="Phase"/> is <see cref="FishingPhase.Caught"/>.</summary>
    [SerializeOrder(3)]
    public ushort ItemId { get; set; }

    /// <summary>With <see cref="FishingPhase.Caught"/>: the zone never left the mark in the contest.</summary>
    [SerializeOrder(4)]
    public bool IsPerfect { get; set; }

    /// <summary>With a fish caught: its weight in grams. Not sent before the landing (ADR-209).</summary>
    [SerializeOrder(5)]
    public uint WeightGrams { get; set; }

    /// <summary>With a fish caught: its size, raised by a perfect contest; <see cref="FishSize.None"/> for rubbish.</summary>
    [SerializeOrder(6)]
    public FishSize Size { get; set; }

    /// <summary>With a fish caught: it beat the heaviest of its species this character had landed.</summary>
    [SerializeOrder(7)]
    public bool IsRecord { get; set; }

    /// <summary>Item id of the bait on the hook of this cast; <c>0</c> for a bare hook.</summary>
    [SerializeOrder(8)]
    public ushort BaitId { get; set; }
}
