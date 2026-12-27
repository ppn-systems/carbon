// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Exchange.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.PlayerTrade;

/// <summary>Player-to-player trade (ADR-059).</summary>
/// <remarks>
/// Requests are queued on the world tick (ADR-017); the trade state is pushed to both
/// players with PlayerTradeStatus, so these handlers reply with a MutationResult only when the world refused the request.
/// The packet rate limits only stop floods: the gameplay limit (3 requests a minute) is the world's.
/// </remarks>
[PacketHandler("Carbon.PlayerTrade")]
public sealed class PlayerTradeHandlers
{
    private readonly IConnectionPort<IWorldPlayerTradeService> _trades;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="PlayerTradeHandlers"/> class.</summary>
    public PlayerTradeHandlers(IConnectionPort<IWorldPlayerTradeService> trades, ISessionTransportRegistry transports)
    {
        _trades = trades ?? throw new ArgumentNullException(nameof(trades));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x50E0</c>. Asks a nearby player to trade.</summary>
    [PacketOpcode(ItemOpCode.PlayerTradeRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(6, 5)]
    public async ValueTask HandlePlayerTradeRequestAsync(IPacketContext<PlayerTradeRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ulong target = context.Packet.TargetNetworkId;
        WorldMutationOutcome outcome = await _trades.Resolve(connectionId).SubmitTradeRequestAsync(connectionId, target).ConfigureAwait(false);
        await ReplyTradeFailureAsync(sender, outcome, ItemOpCode.PlayerTradeRequest, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x50E2</c>. Accepts or declines a trade request.</summary>
    [PacketOpcode(ItemOpCode.PlayerTradeRespond)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandlePlayerTradeRespondAsync(IPacketContext<PlayerTradeRespond> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        PlayerTradeRespond p = context.Packet;
        WorldMutationOutcome outcome = await _trades.Resolve(connectionId).SubmitTradeRespondAsync(connectionId, p.RequesterNetworkId, p.Accept).ConfigureAwait(false);
        await ReplyTradeFailureAsync(sender, outcome, ItemOpCode.PlayerTradeRespond, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x50E4</c>. Replaces the own offer in an open trade.</summary>
    [PacketOpcode(ItemOpCode.PlayerTradeOffer)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandlePlayerTradeOfferAsync(IPacketContext<PlayerTradeOffer> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Copied before the first await: the pooled packet and its arrays may be recycled while suspended, so the three
        // line arrays are copied below ([.. x]). Offers are rare player actions (normal path), so the copy is fine.
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        PlayerTradeOffer p = context.Packet;
        if (p.BagSlots is not { Length: <= PlayerTradeOffer.MaxLines } bagSlots ||
            p.ItemIds is not { } itemIds || itemIds.Length != bagSlots.Length ||
            p.Quantities is not { } quantities || quantities.Length != bagSlots.Length ||
            p.Gold < 0)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, ItemOpCode.PlayerTradeOffer, ct).ConfigureAwait(false);
            return;
        }

        WorldMutationOutcome outcome = await _trades.Resolve(connectionId).SubmitTradeOfferAsync(
            connectionId,
            p.SessionId,
            p.Gold,
            [.. bagSlots],
            [.. itemIds],
            [.. quantities]).ConfigureAwait(false);
        await ReplyTradeFailureAsync(sender, outcome, ItemOpCode.PlayerTradeOffer, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x50E6</c>. Lock, unlock, confirm or cancel.</summary>
    [PacketOpcode(ItemOpCode.PlayerTradeCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandlePlayerTradeCommandAsync(IPacketContext<PlayerTradeCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        PlayerTradeCommand p = context.Packet;
        WorldMutationOutcome outcome = await _trades.Resolve(connectionId).SubmitTradeCommandAsync(connectionId, p.SessionId, p.Action, p.Revision).ConfigureAwait(false);
        await ReplyTradeFailureAsync(sender, outcome, ItemOpCode.PlayerTradeCommand, ct).ConfigureAwait(false);
    }

    // The trade state itself already went out as a PlayerTradeStatus; only queue-level failures (rate limited,
    // shutting down) would otherwise go unanswered.
    private static ValueTask ReplyTradeFailureAsync(IPacketSender sender, WorldMutationOutcome outcome, ushort opCode, CancellationToken ct) =>
        outcome.Status == OpStatus.Ok
            ? ValueTask.CompletedTask
            : PacketReplies.SendMutationAsync(sender, outcome.Status, opCode, ct);
}
