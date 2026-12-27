// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Farming.C2S;

/// <summary>
/// Client plants, waters, harvests or clears one farm plot, with the item in the selected hotbar slot (ADR-103 D8).
/// Water aimed at a water tile fills the watering can. Answered with <c>MutationResultEvent</c>; the changed plot arrives as
/// <c>FarmPlotsChangedEvent</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FarmAction : PacketBase<FarmAction>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.FarmAction;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public FarmActionKind Action { get; set; }

    /// <summary>World tile X.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>World tile Y.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }
}
