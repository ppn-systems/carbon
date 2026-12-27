// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items.Exchange;
using Carbon.Economy.Trading;
using Carbon.Items.Containers;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// What a player does in the window of an open trade (ADR-059): offer, lock, unlock and confirm, and the swap the second
/// confirm runs. Call under the world lock.
/// </summary>
/// <param name="trades">The requests and running trades.</param>
/// <param name="players">Players in the world.</param>
/// <param name="clock">The world clock.</param>
/// <param name="pair">Whether the two may still trade.</param>
/// <param name="swap">The finishing swap.</param>
/// <param name="announcer">What the players are told.</param>
internal sealed class PlayerTradeWindow(
    PlayerTradeTable trades,
    PlayerRegistry players,
    IWorldClock clock,
    TradePairCheck pair,
    PlayerTradeSwap swap,
    PlayerTradeAnnouncer announcer)
{
    /// <summary>Replaces the player's whole offer, when their bag and wallet hold it.</summary>
    /// <returns>The refusal, or <see cref="PlayerTradeResult.None"/> when the offer was taken.</returns>
    public PlayerTradeResult Offer(
        ulong connectionId,
        uint sessionId,
        long gold,
        ReadOnlySpan<ushort> bagSlots,
        ReadOnlySpan<ushort> itemIds,
        ReadOnlySpan<ushort> quantities)
    {
        if (!this.TryResolveOpen(connectionId, sessionId, out ActivePlayerTrade? trade, out int side, out PlayerState? state))
        {
            return PlayerTradeResult.NotFound;
        }

        Span<PlayerTradeLine> lines = stackalloc PlayerTradeLine[TradeAgreement.MaxLines];
        PlayerTradeResult refusal = Read(state, gold, bagSlots, itemIds, quantities, lines);
        if (refusal != PlayerTradeResult.None)
        {
            announcer.Status(trade, side, refusal);
            return refusal;
        }

        trade.Agreement.ReplaceOffer(side, gold, lines[..bagSlots.Length]);
        announcer.Both(trade, PlayerTradeResult.None);
        return PlayerTradeResult.None;
    }

    /// <summary>
    /// Applies a Lock, Unlock or Confirm press at the offer revision the window showed. The press that confirms the second
    /// side swaps: <paramref name="swapped"/> is then the trade, which the caller ends with the returned result.
    /// </summary>
    /// <returns>The refusal or how the swap went, or <see cref="PlayerTradeResult.None"/> when the press was taken.</returns>
    public PlayerTradeResult Press(
        ulong connectionId,
        uint sessionId,
        PlayerTradeAction action,
        uint revision,
        out ActivePlayerTrade? swapped)
    {
        swapped = null;
        if (!this.TryResolveOpen(connectionId, sessionId, out ActivePlayerTrade? trade, out int side, out _))
        {
            return PlayerTradeResult.NotFound;
        }

        ulong now = clock.CurrentTick;
        TradeAgreement agreement = trade.Agreement;
        switch (action)
        {
            case PlayerTradeAction.Lock:
                if (!agreement.TryLock(side, revision, now))
                {
                    return this.Stale(trade, side);
                }

                break;
            case PlayerTradeAction.Unlock:
                agreement.Unlock();
                break;
            case PlayerTradeAction.Confirm:
                if (!agreement.TryConfirm(side, revision, now))
                {
                    return this.Stale(trade, side);
                }

                if (agreement.IsConfirmedByBoth)
                {
                    swapped = trade;
                    return this.Swap(trade, now);
                }

                break;
            case PlayerTradeAction.Cancel:
            default:
                return PlayerTradeResult.Invalid;
        }

        announcer.Both(trade, PlayerTradeResult.None);
        return PlayerTradeResult.None;
    }

    // The packet names its lines in three columns; columns that do not line up name no offer.
    private static PlayerTradeResult Read(
        PlayerState state,
        long gold,
        ReadOnlySpan<ushort> bagSlots,
        ReadOnlySpan<ushort> itemIds,
        ReadOnlySpan<ushort> quantities,
        Span<PlayerTradeLine> lines)
    {
        int count = bagSlots.Length;
        if (count > TradeAgreement.MaxLines || itemIds.Length != count || quantities.Length != count)
        {
            return gold > state.Wallet.Gold ? PlayerTradeResult.GoldLimit : PlayerTradeResult.Invalid;
        }

        for (int i = 0; i < count; i++)
        {
            lines[i] = new PlayerTradeLine(bagSlots[i], new ItemSlot(itemIds[i], quantities[i]));
        }

        return PlayerTradeOfferCheck.Read(state.Inventory.Slots, state.Wallet.Gold, gold, lines[..count], lines);
    }

    // The pair is checked once more before anything moves.
    private PlayerTradeResult Swap(ActivePlayerTrade trade, ulong now)
    {
        PlayerTradeResult refusal = pair.CheckAccepted(trade, now, out PlayerState? a, out PlayerState? b);
        return refusal == PlayerTradeResult.None ? swap.Run(trade, a!, b!, now) : refusal;
    }

    private bool TryResolveOpen(
        ulong connectionId,
        uint sessionId,
        [NotNullWhen(true)] out ActivePlayerTrade? trade,
        out int side,
        [NotNullWhen(true)] out PlayerState? state)
    {
        side = -1;
        state = null;
        if (!trades.TryGetOwn(connectionId, out trade) ||
            trade.Id != sessionId ||
            !trade.Agreement.IsRunning ||
            !players.TryGetByConnection(connectionId, out state))
        {
            trade = null;
            return false;
        }

        side = trade.SideOf(connectionId);
        return side >= 0;
    }

    private PlayerTradeResult Stale(ActivePlayerTrade trade, int side)
    {
        announcer.Status(trade, side, PlayerTradeResult.Invalid);
        return PlayerTradeResult.Invalid;
    }
}
