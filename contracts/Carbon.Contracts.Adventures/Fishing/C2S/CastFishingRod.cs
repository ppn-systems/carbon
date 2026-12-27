// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Fishing.C2S;

/// <summary>
/// The client casts the rod in the selected hotbar slot at a water tile (ADR-083 D1). Answered with a
/// <c>MutationResultEvent</c>; an accepted cast also pushes <see cref="FishingChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CastFishingRod : PacketBase<CastFishingRod>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.CastFishingRod;

    /// <summary>Water tile X.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>Water tile Y.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }
}
