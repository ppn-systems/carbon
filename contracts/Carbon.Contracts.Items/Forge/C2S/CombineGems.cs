// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client combines equal gems into one of the next level at a forge (ADR-093, ADR-099). Answered with a <c>MutationResult</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CombineGems : PacketBase<CombineGems>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CombineGems;

    /// <summary>Bag slot of one of the gems.</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }
}
