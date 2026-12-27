// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Creative.C2S;

/// <summary>
/// Client in Creative Mode puts a stack into one slot, or empties it (ADR-078). Answered with a <c>MutationResult</c>; the slots that changed are pushed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SetCreativeSlot : PacketBase<SetCreativeSlot>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.SetCreativeSlot;

    /// <summary>The item; 0 empties the slot.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>How many; 0 empties the slot.</summary>
    [SerializeOrder(1)]
    public ushort Quantity { get; set; }

    /// <summary>The slot.</summary>
    [SerializeOrder(2)]
    public ushort TargetSlot { get; set; }
}
