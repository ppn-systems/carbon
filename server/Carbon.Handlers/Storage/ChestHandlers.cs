// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Storage;
using Carbon.Contracts.Items.Storage.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Storage;

/// <summary>Storage chests and nearby chests (ADR-072, ADR-123).</summary>
/// <remarks>
/// Storage chests (ADR-072). Requests are queued on the world tick (ADR-017); the chest state is pushed with
/// ChestChangedEvent to every player watching it, so these handlers reply only on failure.
/// Nearby chests (ADR-123). Both requests run on the world tick (ADR-017) and are answered by a push, so these
/// handlers reply only on failure.
/// </remarks>
[PacketHandler("Carbon.Storage")]
public sealed class ChestHandlers
{
    private readonly IConnectionPort<IWorldStorageService> _chests;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="ChestHandlers"/> class.</summary>
    public ChestHandlers(IConnectionPort<IWorldStorageService> chests, ISessionTransportRegistry transports)
    {
        _chests = chests ?? throw new ArgumentNullException(nameof(chests));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x5080</c>. Opens or closes a storage chest window; replies with <c>MutationResultEvent</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.OpenChest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10)]
    public async ValueTask HandleChestOpenAsync(IPacketContext<OpenChest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        OpenChest p = context.Packet;
        WorldMutationOutcome outcome = await _chests.Resolve(connectionId).SubmitChestOpenAsync(connectionId, p.TileX, p.TileY, p.Open).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.OpenChest, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x5082</c>. Moves items between the bag and a chest slot; replies with <c>MutationResultEvent</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.TransferChestItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(40, 20)]
    public async ValueTask HandleChestTransferAsync(IPacketContext<TransferChestItem> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        TransferChestItem p = context.Packet;
        WorldMutationOutcome outcome = await _chests.Resolve(connectionId).SubmitChestTransferAsync(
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
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.TransferChestItem, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x5084</c>. Moves bag stacks into nearby chests; replies with <c>MutationResultEvent</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.QuickStackItems)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(2, 2)]
    public async ValueTask HandleQuickStackAsync(IPacketContext<QuickStackItems> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ulong excludedSlots = context.Packet.ExcludedSlots;
        WorldMutationOutcome outcome = await _chests.Resolve(connectionId).SubmitQuickStackAsync(connectionId, excludedSlots).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.QuickStackItems, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x5086</c>. Starts or stops the totals pushes of nearby chests; replies with <c>MutationResultEvent</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.WatchStorage)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleStorageWatchAsync(IPacketContext<WatchStorage> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        StorageWatchPurpose purpose = context.Packet.Purpose;
        WorldMutationOutcome outcome = Enum.IsDefined(purpose)
            ? await _chests.Resolve(connectionId).SubmitStorageWatchAsync(connectionId, purpose).ConfigureAwait(false)
            : new WorldMutationOutcome(OpStatus.Invalid, 0);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.WatchStorage, ct).ConfigureAwait(false);
        }
    }
}
