// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Items;

// Storage chests (ADR-072). Requests are queued on the world tick (ADR-017); the chest state is pushed with
// ChestStatus to every player watching it, so these handlers reply only on failure.
public sealed partial class ItemHandlers
{
    /// <summary>Opcode <c>0x40D0</c>. Opens or closes a storage chest window; replies with <c>MutationResult</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.ChestOpen)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10)]
    public async ValueTask HandleChestOpenAsync(IPacketContext<ChestOpenRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ChestOpenRequest p = context.Packet;
        WorldMutationOutcome outcome = await _world.Storage.SubmitChestOpenAsync(connectionId, p.TileX, p.TileY, p.Open).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.ChestOpen, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x40D1</c>. Moves items between the bag and a chest slot; replies with <c>MutationResult</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.ChestTransfer)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(40, 20)]
    public async ValueTask HandleChestTransferAsync(IPacketContext<ChestTransferRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ChestTransferRequest p = context.Packet;
        WorldMutationOutcome outcome = await _world.Storage.SubmitChestTransferAsync(
            connectionId,
            p.TileX,
            p.TileY,
            p.ChestSlot,
            p.Take,
            p.BagSlot,
            p.Quantity,
            p.ExpectedItemId).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.ChestTransfer, ct).ConfigureAwait(false);
        }
    }
}
