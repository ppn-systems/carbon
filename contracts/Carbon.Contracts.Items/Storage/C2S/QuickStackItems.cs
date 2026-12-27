// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Storage.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Storage.C2S;

/// <summary>
/// Client asks to move its bag stacks (never the hotbar) into the chests in reach that already hold the item
/// (ADR-123). Answered with <see cref="QuickStackItemsReply"/>; a refusal is a <see cref="Common.MutationResultEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class QuickStackItems : PacketBase<QuickStackItems>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.QuickStackItems;

    /// <summary>Bit <c>n</c> set keeps inventory slot <c>n</c> where it is (favourites).</summary>
    [SerializeOrder(0)]
    public ulong ExcludedSlots { get; set; }
}
