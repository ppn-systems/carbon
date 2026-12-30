// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// Player-to-player trade on the server (ADR-059): the queue and the order of steps. Requests, answers, offers and button
/// presses are drained on the world tick (ADR-017), so every check and the swap run under the world lock, one command at
/// a time. Offers only name bag slots; both bags are frozen while the trade is open, and the swap re-checks everything.
/// </summary>
internal sealed class PlayerTradeService : ITradeExits, IClosesWithWorld, IWorldPlayerTradeService
{
    private readonly WorldCommandQueue _commands = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly Action<ulong, ulong, bool> _answer;
    private readonly PlayerRegistry _players;
    private readonly IWorldClock _clock;
    private readonly TradePairCheck _pair;
    private readonly ChatInvitations _invitations;
    private readonly PlayerTradeAnnouncer _announcer;
    private readonly PlayerTradeTable _trades;
    private readonly PlayerTradeRequestRule _requests;
    private readonly PlayerTradeWindow _window;

    public PlayerTradeService(
        PlayerRegistry players, IWorldClock clock, PlayerTradeTable trades, TradePairCheck pair,
        PlayerTradeRequestRule requests, PlayerTradeWindow window, ChatInvitations invitations, PlayerTradeAnnouncer announcer)
    {
        _players = players;
        _clock = clock;
        _trades = trades;
        _pair = pair;
        _requests = requests;
        _window = window;
        _invitations = invitations;
        _announcer = announcer;
        _execute = this.Execute;
        _answer = (connectionId, requester, accept) => _ = this.SubmitTradeRespondAsync(connectionId, requester, accept).AsTask();
    }

    /// <summary>Gets the number of characters whose requests are still counted against the limit.</summary>
    internal int RequesterCount => _requests.RequesterCount;

    /// <summary>Gets the number of declines that still hold someone off.</summary>
    internal int CooldownCount => _requests.CooldownCount;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeRequestAsync(ulong connectionId, ulong targetNetworkId) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.PlayerTradeRequest, connectionId, targetNetworkId, 0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeRespondAsync(ulong connectionId, ulong requesterNetworkId, bool accept) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.PlayerTradeRespond, connectionId, requesterNetworkId, accept ? (ushort)1 : (ushort)0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeOfferAsync(ulong connectionId, uint sessionId, long gold, ushort[] bagSlots, ushort[] itemIds, ushort[] quantities) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.PlayerTradeOffer, connectionId, sessionId, new OfferPayload(gold, bagSlots, itemIds, quantities));

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeLockAsync(ulong connectionId, uint sessionId, uint revision) =>
        this.SubmitPressAsync(connectionId, sessionId, PlayerTradeAction.Lock, revision);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeUnlockAsync(ulong connectionId, uint sessionId) =>
        this.SubmitPressAsync(connectionId, sessionId, PlayerTradeAction.Unlock, 0U);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeConfirmAsync(ulong connectionId, uint sessionId, uint revision) =>
        this.SubmitPressAsync(connectionId, sessionId, PlayerTradeAction.Confirm, revision);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeCancelAsync(ulong connectionId, uint sessionId) =>
        this.SubmitPressAsync(connectionId, sessionId, PlayerTradeAction.Cancel, 0U);

    private ValueTask<WorldMutationOutcome> SubmitPressAsync(ulong connectionId, uint sessionId, PlayerTradeAction action, uint revision) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.PlayerTradeCommand, connectionId, sessionId, (byte)action, 0, unchecked((int)revision));

    /// <summary>Fails every queued request (world shutting down).</summary>
    public void FailPending() => _commands.FailAll(OpStatus.Conflict);

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    /// <summary>Runs the queued trade requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    /// <summary>Cancels the trade of a player leaving the world; nothing has moved yet, so nothing is lost. Call under the world lock.</summary>
    public void RemovePlayerLocked(ulong connectionId)
    {
        if (_trades.TryGet(connectionId, out ActivePlayerTrade? trade))
        {
            this.Close(trade, PlayerTradeResult.Disconnected);
        }
    }

    /// <summary>
    /// Expires unanswered requests and cancels trades whose players walked apart, died or entered combat. Call on the
    /// tick, under the world lock. Allocation-free.
    /// </summary>
    public void TickLocked()
    {
        const int MostClosedPerTick = 16;
        ulong now = _clock.CurrentTick;
        int closed = 0;
        for (int i = 0; i < _trades.Count && closed < MostClosedPerTick; i++)
        {
            ActivePlayerTrade trade = _trades[i];
            PlayerTradeResult reason = this.CheckRunning(trade, now);
            if (reason != PlayerTradeResult.None)
            {
                this.Close(trade, reason);
                closed++;
                i--;
            }
        }

        _requests.Forget(now);
    }

    /// <summary>Asks <paramref name="targetNetworkId"/> to trade. Call under the world lock.</summary>
    public PlayerTradeResult RequestLocked(ulong connectionId, ulong targetNetworkId)
    {
        if (!_players.TryGetByConnection(connectionId, out PlayerState? requester))
        {
            return PlayerTradeResult.NotFound;
        }

        ulong now = _clock.CurrentTick;
        _ = _players.TryGetByNetworkId(targetNetworkId, out PlayerState? target);
        PlayerTradeResult refusal = _requests.Check(requester, target, now);
        if (refusal != PlayerTradeResult.None)
        {
            _announcer.Refusal(connectionId, refusal, target);
            return refusal;
        }

        _requests.Sent(requester, now);
        ulong invited = target!.Session.ConnectionId;
        ActivePlayerTrade trade = _trades.Request(connectionId, invited, now);
        _invitations.Add(new ChatInvitation(
            invited, requester.Session.PlayerNetworkId, requester.Session.CharacterName, SystemNoticeKind.TradeInvite, PlayerTradeTable.RequestTimeoutSeconds, _answer));
        _announcer.Invite(invited, requester);
        _announcer.Status(trade, 0, PlayerTradeResult.None);
        return PlayerTradeResult.None;
    }

    /// <summary>Accepts or declines a request. Call under the world lock.</summary>
    public PlayerTradeResult RespondLocked(ulong connectionId, ulong requesterNetworkId, bool accept)
    {
        if (!_trades.TryGetPending(connectionId, out ActivePlayerTrade? trade) ||
            !_players.TryGetByConnection(trade.Requester, out PlayerState? requester) ||
            requester.Session.PlayerNetworkId != requesterNetworkId ||
            !_players.TryGetByConnection(connectionId, out PlayerState? target))
        {
            _ = _players.TryGetByNetworkId(requesterNetworkId, out PlayerState? named);
            _announcer.Refusal(connectionId, PlayerTradeResult.NotFound, named);
            return PlayerTradeResult.NotFound;
        }

        ulong now = _clock.CurrentTick;
        if (!accept)
        {
            _requests.Declined(requester, target, now);
            this.Close(trade, PlayerTradeResult.Declined);
            return PlayerTradeResult.None;
        }

        PlayerTradeResult refusal = _pair.Check(requester, target, now);
        if (refusal != PlayerTradeResult.None)
        {
            this.Close(trade, refusal);
            return refusal;
        }

        _trades.Accept(trade);
        _announcer.Both(trade, PlayerTradeResult.None);
        return PlayerTradeResult.None;
    }

    /// <summary>Applies a Lock, Unlock, Confirm or Cancel press, at the offer revision the window showed. Call under the world lock.</summary>
    public PlayerTradeResult CommandLocked(ulong connectionId, uint sessionId, PlayerTradeAction action, uint revision)
    {
        // Cancel is taken from a request too, not only in the window of an open trade.
        if (action == PlayerTradeAction.Cancel)
        {
            if (!_trades.TryGet(connectionId, out ActivePlayerTrade? any) || any.Id != sessionId)
            {
                return PlayerTradeResult.NotFound;
            }

            this.Close(any, PlayerTradeResult.Cancelled);
            return PlayerTradeResult.None;
        }

        PlayerTradeResult result = _window.Press(connectionId, sessionId, action, revision, out ActivePlayerTrade? swapped);
        if (swapped is null)
        {
            return result;
        }

        this.Close(swapped, result);
        return result == PlayerTradeResult.Completed ? PlayerTradeResult.None : result;
    }

    private PlayerTradeResult CheckRunning(ActivePlayerTrade trade, ulong now) =>
        trade.Agreement.Phase != PlayerTradePhase.Requested ? _pair.CheckAccepted(trade, now, out _, out _)
        : trade.Agreement.HasRequestExpired(now) ? PlayerTradeResult.TimedOut
        : PlayerTradeResult.None;

    private void Close(ActivePlayerTrade trade, PlayerTradeResult result)
    {
        // The invited player of an unanswered request also hears that it ended, so its notice goes away.
        if (_trades.TryClose(trade))
        {
            _announcer.Both(trade, result);
        }
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        ulong target = (uint)command.TileX | ((ulong)(uint)command.TileY << 32);
        // Only the four trade kinds are ever queued here.
        PlayerTradeResult result =
            command.Kind == WorldCommandKind.PlayerTradeRequest ? this.RequestLocked(command.ConnectionId, target)
            : command.Kind == WorldCommandKind.PlayerTradeRespond ? this.RespondLocked(command.ConnectionId, target, command.Arg0 != 0)
            : command.Kind == WorldCommandKind.PlayerTradeOffer && command.Payload is OfferPayload offer
                ? _window.Offer(command.ConnectionId, (uint)target, offer.Gold, offer.BagSlots, offer.ItemIds, offer.Quantities)
            : command.Kind == WorldCommandKind.PlayerTradeCommand
                ? this.CommandLocked(command.ConnectionId, (uint)target, (PlayerTradeAction)(byte)command.Arg0, unchecked((uint)command.Arg2))
            : PlayerTradeResult.Invalid;

        // The players already hear the outcome as a PlayerTradeChangedEvent; the command itself was taken.
        return new WorldMutationOutcome(OpStatus.Ok, (uint)result);
    }

    /// <summary>An offer's variable-length lines, carried through the command queue (normal path, not the tick).</summary>
    private sealed record OfferPayload(long Gold, ushort[] BagSlots, ushort[] ItemIds, ushort[] Quantities);
}
