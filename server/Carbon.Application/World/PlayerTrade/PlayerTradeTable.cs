// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Trading;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// The requests and running trades of a world: who is in which, who has one waiting and whose bag is frozen. A player is
/// in at most one. Only touched under the world lock.
/// </summary>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class PlayerTradeTable(ushort tickRate) : ITradeLocks
{
    /// <summary>Seconds a request waits for an answer.</summary>
    public const int RequestTimeoutSeconds = OfferLifetimes.TradeSeconds;

    private readonly Dictionary<ulong, ActivePlayerTrade> _byConnection = new(8);
    private readonly Dictionary<ulong, ActivePlayerTrade> _pendingByTarget = new(8);
    private readonly List<ActivePlayerTrade> _trades = new(8);
    private uint _nextId;

    /// <summary>Gets the number of running trades and requests.</summary>
    public int Count => _trades.Count;

    /// <summary>Gets a trade or request, oldest first.</summary>
    public ActivePlayerTrade this[int index] => _trades[index];

    /// <summary>Gets whether the player sent a request, was sent one or trades.</summary>
    public bool IsTaken(ulong connectionId) => _byConnection.ContainsKey(connectionId) || _pendingByTarget.ContainsKey(connectionId);

    /// <summary>Gets whether the player is in an accepted trade, so their bag is frozen.</summary>
    public bool IsBagFrozen(ulong connectionId) =>
        _byConnection.TryGetValue(connectionId, out ActivePlayerTrade? trade) && trade.Agreement.IsRunning;

    /// <summary>Gets the player's own request or trade, else the request waiting for their answer.</summary>
    public bool TryGet(ulong connectionId, [NotNullWhen(true)] out ActivePlayerTrade? trade) =>
        _byConnection.TryGetValue(connectionId, out trade) || _pendingByTarget.TryGetValue(connectionId, out trade);

    /// <summary>Gets the player's own request or trade: not a request they have yet to answer.</summary>
    public bool TryGetOwn(ulong connectionId, [NotNullWhen(true)] out ActivePlayerTrade? trade) =>
        _byConnection.TryGetValue(connectionId, out trade);

    /// <summary>Gets the request waiting for the player's answer.</summary>
    public bool TryGetPending(ulong connectionId, [NotNullWhen(true)] out ActivePlayerTrade? trade) =>
        _pendingByTarget.TryGetValue(connectionId, out trade);

    /// <summary>Records a new request.</summary>
    public ActivePlayerTrade Request(ulong requester, ulong target, ulong now)
    {
        TradeAgreement agreement = new(
            now,
            SimulationTicks.Whole(RequestTimeoutSeconds, tickRate),
            (ulong)SimulationTicks.RoundedUp(TradeAgreement.ConfirmCountdownSeconds, tickRate));
        ActivePlayerTrade trade = new(++_nextId == 0 ? ++_nextId : _nextId, requester, target, agreement);
        _trades.Add(trade);
        _byConnection[requester] = trade;
        _pendingByTarget[target] = trade;
        return trade;
    }

    /// <summary>The request was accepted: it is the invited player's trade too.</summary>
    public void Accept(ActivePlayerTrade trade)
    {
        _ = _pendingByTarget.Remove(trade.Target);
        _byConnection[trade.Target] = trade;
        trade.Agreement.Accept();
    }

    /// <summary>Ends the trade and takes it out.</summary>
    /// <returns><see langword="false"/> when it was already closed.</returns>
    public bool TryClose(ActivePlayerTrade trade)
    {
        if (!trade.Agreement.TryClose())
        {
            return false;
        }

        _ = _trades.Remove(trade);
        RemoveIfSame(_byConnection, trade.Requester, trade);
        RemoveIfSame(_byConnection, trade.Target, trade);
        RemoveIfSame(_pendingByTarget, trade.Target, trade);
        return true;
    }

    private static void RemoveIfSame(Dictionary<ulong, ActivePlayerTrade> map, ulong connectionId, ActivePlayerTrade trade)
    {
        if (map.TryGetValue(connectionId, out ActivePlayerTrade? held) && ReferenceEquals(held, trade))
        {
            _ = map.Remove(connectionId);
        }
    }

    bool ITradeLocks.IsTrading(ulong connectionId) => this.TryGet(connectionId, out _);
}
