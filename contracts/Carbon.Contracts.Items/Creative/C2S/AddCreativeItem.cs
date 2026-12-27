// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Creative.C2S;

/// <summary>
/// Client in Creative Mode takes an item of the catalog into its bag (ADR-078). Answered with a <c>MutationResult</c>; the slots that changed are pushed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AddCreativeItem : PacketBase<AddCreativeItem>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.AddCreativeItem;

    /// <summary>The item.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>How many.</summary>
    [SerializeOrder(1)]
    public ushort Quantity { get; set; }
}
