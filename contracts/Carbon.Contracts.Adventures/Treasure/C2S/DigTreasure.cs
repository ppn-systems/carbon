// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Treasure.C2S;

/// <summary>
/// Client digs for the treasure where it stands (ADR-088). Answered with a <c>MutationResult</c>; what happens next is pushed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DigTreasure : PacketBase<DigTreasure>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.DigTreasure;
}
