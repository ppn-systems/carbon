// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Duels;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Items.Exchange;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>Who may ask whom to trade (ADR-059): the order of the refusals, the limit of requests and the wait after a decline.</summary>
/// <param name="trades">The requests and running trades.</param>
/// <param name="duels">The duel invitations and duels.</param>
/// <param name="blocks">Who blocks whom.</param>
/// <param name="pair">Whether the two may trade.</param>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class PlayerTradeRequestRule(PlayerTradeTable trades, DuelTable duels, PlayerBlocks blocks, TradePairCheck pair, ushort tickRate)
{
    private readonly RequestLimit _limit = new(RequestLimit.PerWindow, SimulationTicks.Whole(RequestLimit.WindowSeconds, tickRate));
    private readonly DeclineCooldowns _cooldowns = new(SimulationTicks.Whole(DeclineCooldowns.Seconds, tickRate));

    /// <summary>Gets the number of characters whose requests are still counted against the limit.</summary>
    public int RequesterCount => _limit.Count;

    /// <summary>Gets the number of declines that still hold someone off.</summary>
    public int CooldownCount => _cooldowns.Count;

    /// <summary>Gets why <paramref name="requester"/> may not ask <paramref name="target"/> now. Asking costs nothing.</summary>
    public PlayerTradeResult Check(PlayerState requester, PlayerState? target, ulong now) =>
        _limit.IsReached(requester.Session.CharacterId, now) ? PlayerTradeResult.RateLimited
        : target is null ? PlayerTradeResult.NotFound
        : ReferenceEquals(target, requester) ? PlayerTradeResult.Invalid
        // One question at a time (ADR-147): a duel invitation waiting on either side holds a trade off.
        : this.IsAsked(requester.Session.ConnectionId) || this.IsAsked(target.Session.ConnectionId) ? PlayerTradeResult.Busy
        // Neutral, as for parties: a blocked player is not told.
        : blocks.IsBetween(requester, target) ? PlayerTradeResult.Busy
        : _cooldowns.Holds(requester.Session.CharacterId, target.Session.CharacterId, now) ? PlayerTradeResult.Cooldown
        : pair.Check(requester, target, now);

    /// <summary>Gets why the two may not open the window now that <paramref name="target"/> accepts.</summary>
    public PlayerTradeResult CheckAnswer(PlayerState requester, PlayerState target, ulong now) => pair.Check(requester, target, now);

    private bool IsAsked(ulong connectionId) =>
        trades.IsTaken(connectionId) || (duels.TryGet(connectionId, out ActiveDuel? duel) && duel.Phase == DuelPhase.Invited);

    /// <summary>A request was sent: it counts against the limit.</summary>
    public void Sent(PlayerState requester, ulong now) => _limit.Record(requester.Session.CharacterId, now);

    /// <summary><paramref name="target"/> declined <paramref name="requester"/>, who now waits.</summary>
    public void Declined(PlayerState requester, PlayerState target, ulong now) =>
        _cooldowns.Start(requester.Session.CharacterId, target.Session.CharacterId, now);

    /// <summary>Forgets, on every whole minute, the limits and waits that ran out. Allocation-free.</summary>
    public void Forget(ulong now)
    {
        if (now % SimulationTicks.Whole(60UL, tickRate) != 0UL)
        {
            return;
        }

        _cooldowns.Forget(now);
        _limit.Forget(now);
    }
}
