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

// Nearby chests (ADR-123). Both requests run on the world tick (ADR-017) and are answered by a push, so these
// handlers reply only on failure.
public sealed partial class ItemHandlers
{
    /// <summary>Opcode <c>0x40D2</c>. Moves bag stacks into nearby chests; replies with <c>MutationResult</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.QuickStack)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(2, 2)]
    public async ValueTask HandleQuickStackAsync(IPacketContext<QuickStackRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ulong excludedSlots = context.Packet.ExcludedSlots;
        WorldMutationOutcome outcome = await _world.Storage.SubmitQuickStackAsync(connectionId, excludedSlots).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.QuickStack, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x40D3</c>. Starts or stops the totals pushes of nearby chests; replies with <c>MutationResult</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.StorageWatch)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleStorageWatchAsync(IPacketContext<StorageWatchRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        StorageWatchPurpose purpose = context.Packet.Purpose;
        WorldMutationOutcome outcome = Enum.IsDefined(purpose)
            ? await _world.Storage.SubmitStorageWatchAsync(connectionId, purpose).ConfigureAwait(false)
            : new WorldMutationOutcome(OpStatus.Invalid, 0);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.StorageWatch, ct).ConfigureAwait(false);
        }
    }
}
