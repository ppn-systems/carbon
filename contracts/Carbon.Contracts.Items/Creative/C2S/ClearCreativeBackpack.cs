// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Creative.C2S;

/// <summary>
/// Client in Creative Mode empties its backpack (ADR-078). Answered with a <c>MutationResult</c>; the slots that changed are pushed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ClearCreativeBackpack : PacketBase<ClearCreativeBackpack>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ClearCreativeBackpack;
}
