// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Shrines.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Shrines.C2S;

/// <summary>
/// The client prays at the shrine prop on a tile (ADR-126 D10). Answered with a <c>MutationResultEvent</c>; an accepted
/// prayer also pushes <see cref="ShrineChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PrayAtShrine : PacketBase<PrayAtShrine>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.PrayAtShrine;

    /// <summary>Tile X of the shrine.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>Tile Y of the shrine.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }
}
