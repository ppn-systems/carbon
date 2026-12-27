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
/// players with PlayerTradeChangedEvent, so these handlers reply with a MutationResult only when the world refused the request.
/// The packet rate limits only stop floods: the gameplay limit (3 requests a minute) is the world's.
/// </remarks>
[PacketHandler("Carbon.PlayerTrade")]
public sealed class PlayerTradeHandlers
{
    private const string Budget = "items:player-trade";

    private readonly IConnectionPort<IWorldPlayerTradeService> _trades;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="PlayerTradeHandlers"/> class.</summary>
    public PlayerTradeHandlers(IConnectionPort<IWorldPlayerTradeService> trades, ISessionTransportRegistry transports)
    {
        _trades = trades ?? throw new ArgumentNullException(nameof(trades));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x50E0</c>. Asks a nearby player to trade.</summary>
    [PacketOpcode(ItemOpCode.RequestPlayerTrade)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(6, 5)]
    public async ValueTask HandleRequestPlayerTradeAsync(IPacketContext<RequestPlayerTrade> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ulong target = context.Packet.TargetNetworkId;
        WorldMutationOutcome outcome = await _trades.Resolve(connectionId).SubmitTradeRequestAsync(connectionId, target).ConfigureAwait(false);
        await ReplyTradeFailureAsync(sender, outcome, ItemOpCode.RequestPlayerTrade, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x50E2</c>. Accepts or declines a trade request.</summary>
    [PacketOpcode(ItemOpCode.AnswerPlayerTrade)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleAnswerPlayerTradeAsync(IPacketContext<AnswerPlayerTrade> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        AnswerPlayerTrade p = context.Packet;
        WorldMutationOutcome outcome = await _trades.Resolve(connectionId).SubmitTradeRespondAsync(connectionId, p.RequesterNetworkId, p.Accept).ConfigureAwait(false);
        await ReplyTradeFailureAsync(sender, outcome, ItemOpCode.AnswerPlayerTrade, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x50E4</c>. Replaces the own offer in an open trade.</summary>
    [PacketOpcode(ItemOpCode.SetPlayerTradeOffer)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleSetPlayerTradeOfferAsync(IPacketContext<SetPlayerTradeOffer> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Copied before the first await: the pooled packet and its rows may be recycled while suspended, so the lines are
        // copied below. Offers are rare player actions (normal path), so the copy is fine.
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        SetPlayerTradeOffer p = context.Packet;
        BagItemWire[] items = p.Items;
        if (p.Gold < 0)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, ItemOpCode.SetPlayerTradeOffer, ct).ConfigureAwait(false);
            return;
        }

        WorldMutationOutcome outcome = await _trades.Resolve(connectionId).SubmitTradeOfferAsync(
            connectionId,
            p.SessionId,
            p.Gold,
            Array.ConvertAll(items, static i => i.Slot),
            Array.ConvertAll(items, static i => i.ItemId),
            Array.ConvertAll(items, static i => i.Quantity)).ConfigureAwait(false);
        await ReplyTradeFailureAsync(sender, outcome, ItemOpCode.SetPlayerTradeOffer, ct).ConfigureAwait(false);
    }

    /// <summary>Locks the own offer.</summary>
    [PacketOpcode(ItemOpCode.LockPlayerTrade)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleLockPlayerTradeAsync(IPacketContext<LockPlayerTrade> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        LockPlayerTrade p = context.Packet;
        return ReplyTradeAsync(context.Sender, _trades.Resolve(connectionId).SubmitTradeLockAsync(connectionId, p.SessionId, p.Revision), ItemOpCode.LockPlayerTrade, context.CancellationToken);
    }

    /// <summary>Takes the own lock back.</summary>
    [PacketOpcode(ItemOpCode.UnlockPlayerTrade)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleUnlockPlayerTradeAsync(IPacketContext<UnlockPlayerTrade> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        UnlockPlayerTrade p = context.Packet;
        return ReplyTradeAsync(context.Sender, _trades.Resolve(connectionId).SubmitTradeUnlockAsync(connectionId, p.SessionId), ItemOpCode.UnlockPlayerTrade, context.CancellationToken);
    }

    /// <summary>Confirms the locked trade.</summary>
    [PacketOpcode(ItemOpCode.ConfirmPlayerTrade)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleConfirmPlayerTradeAsync(IPacketContext<ConfirmPlayerTrade> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ConfirmPlayerTrade p = context.Packet;
        return ReplyTradeAsync(context.Sender, _trades.Resolve(connectionId).SubmitTradeConfirmAsync(connectionId, p.SessionId, p.Revision), ItemOpCode.ConfirmPlayerTrade, context.CancellationToken);
    }

    /// <summary>Cancels the trade or the request.</summary>
    [PacketOpcode(ItemOpCode.CancelPlayerTrade)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleCancelPlayerTradeAsync(IPacketContext<CancelPlayerTrade> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CancelPlayerTrade p = context.Packet;
        return ReplyTradeAsync(context.Sender, _trades.Resolve(connectionId).SubmitTradeCancelAsync(connectionId, p.SessionId), ItemOpCode.CancelPlayerTrade, context.CancellationToken);
    }

    private static async ValueTask ReplyTradeAsync(IPacketSender sender, ValueTask<WorldMutationOutcome> asked, ushort opCode, CancellationToken ct)
    {
        WorldMutationOutcome outcome = await asked.ConfigureAwait(false);
        await ReplyTradeFailureAsync(sender, outcome, opCode, ct).ConfigureAwait(false);
    }

    // The trade state itself already went out as a PlayerTradeChangedEvent; only queue-level failures (rate limited,
    // shutting down) would otherwise go unanswered.
    private static ValueTask ReplyTradeFailureAsync(IPacketSender sender, WorldMutationOutcome outcome, ushort opCode, CancellationToken ct) =>
        outcome.Status == OpStatus.Ok
            ? ValueTask.CompletedTask
            : PacketReplies.SendMutationAsync(sender, outcome.Status, opCode, ct);
}
