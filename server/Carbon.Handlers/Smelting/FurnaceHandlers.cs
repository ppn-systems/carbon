// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Smelting.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Smelting;

/// <summary>Furnace smelting (ADR-053).</summary>
/// <remarks>
/// Requests are queued on the world tick (ADR-017); the furnace state itself is pushed with
/// FurnaceStatus to every player watching it, so these handlers reply only on failure.
/// </remarks>
[PacketHandler("Carbon.Smelting")]
public sealed class FurnaceHandlers
{
    private readonly IConnectionPort<IWorldSmeltingService> _furnaces;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="FurnaceHandlers"/> class.</summary>
    public FurnaceHandlers(IConnectionPort<IWorldSmeltingService> furnaces, ISessionTransportRegistry transports)
    {
        _furnaces = furnaces ?? throw new ArgumentNullException(nameof(furnaces));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x40B0</c>. Opens or closes a furnace window; replies with <c>MutationResult</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.FurnaceOpen)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleFurnaceOpenAsync(IPacketContext<FurnaceOpenRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        FurnaceOpenRequest p = context.Packet;
        WorldMutationOutcome outcome = await _furnaces.Resolve(connectionId).SubmitFurnaceOpenAsync(connectionId, p.TileX, p.TileY, p.Open).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.FurnaceOpen, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x40B1</c>. Moves items between the bag and a furnace slot; replies with <c>MutationResult</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.FurnaceTransfer)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(30, 5)]
    public async ValueTask HandleFurnaceTransferAsync(IPacketContext<FurnaceTransferRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        FurnaceTransferRequest p = context.Packet;
        WorldMutationOutcome outcome = await _furnaces.Resolve(connectionId).SubmitFurnaceTransferAsync(
            connectionId,
            p.TileX,
            p.TileY,
            p.Slot,
            p.Take,
            p.BagSlot,
            p.Quantity,
            p.ExpectedItemId).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.FurnaceTransfer, ct).ConfigureAwait(false);
        }
    }
}
