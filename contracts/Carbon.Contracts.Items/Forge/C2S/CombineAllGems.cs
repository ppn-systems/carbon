// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client combines every gem of one kind that can be at a forge, level upon level (ADR-226). The server does all of it or
/// nothing. Answered with a <c>MutationResult</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CombineAllGems : PacketBase<CombineAllGems>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CombineAllGems;

    /// <summary>The gem kind, as its engine number.</summary>
    [SerializeOrder(0)]
    public byte Kind { get; set; }
}
