// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Growth.C2S;

/// <summary>
/// Client request to reset all allocated primary attributes to <c>0</c> and refund 100% of spent Potential (<c>TN</c>)
/// by consuming one attribute-reset consumable from the backpack (free in Creative Mode; ADR-081).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CharacterRespecRequest : PacketBase<CharacterRespecRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.CharacterRespecRequest;

    /// <summary>Reserved wire byte (<c>0</c> for standard backpack elixir consumption).</summary>
    [SerializeOrder(0)]
    public byte Reserved { get; set; }
}
