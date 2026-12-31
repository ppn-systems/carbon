// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Exchange;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Economy.Trading;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.PlayerTrade;

/// <summary>
/// The offer on its way: sent and not yet pushed back. The next change builds on it, not on what the window still shows,
/// so that quick clicks add up.
/// </summary>
/// <param name="clock">Client clock.</param>
internal sealed class OfferInFlight(TimeProvider clock)
{
    // An offer the server never answers (dropped by its rate limit) is given up after this long.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(3);

    private readonly PlayerTradeLine[] _sent = new PlayerTradeLine[TradeAgreement.MaxLines];
    private readonly PlayerTradeLine[] _pushed = new PlayerTradeLine[TradeAgreement.MaxLines];
    private int _count;
    private long _gold;
    private long _sentAt;
    private PlayerTradeView? _over;

    /// <summary>Gets my offer as it will be once the server has taken everything sent so far.</summary>
    /// <param name="trade">The trade as the window shows it.</param>
    /// <param name="gold">The gold that will be offered.</param>
    /// <returns>The lines that will be offered; valid until the next call.</returns>
    public ReadOnlySpan<PlayerTradeLine> Expected(PlayerTradeView trade, out long gold)
    {
        if (_over is not null && this.IsSettled(trade))
        {
            _over = null;
        }

        if (_over is not null)
        {
            gold = _gold;
            return _sent.AsSpan(0, _count);
        }

        gold = trade.MyGold;
        int count = Math.Min(trade.MyLines.Count, _pushed.Length);
        for (int i = 0; i < count; i++)
        {
            _pushed[i] = trade.MyLines[i];
        }

        return _pushed.AsSpan(0, count);
    }

    /// <summary>Remembers the offer just sent from <paramref name="over"/>.</summary>
    public void Sent(PlayerTradeView over, long gold, ReadOnlySpan<PlayerTradeLine> lines)
    {
        lines.CopyTo(_sent);
        _count = lines.Length;
        _gold = gold;
        _sentAt = clock.GetTimestamp();
        _over = over;
    }

    // Settled: another trade, a refusal, the offer pushed back, or no answer at all.
    private bool IsSettled(PlayerTradeView trade)
    {
        if (trade.SessionId != _over!.SessionId || clock.GetElapsedTime(_sentAt) > s_patience)
        {
            return true;
        }

        return !ReferenceEquals(trade, _over) && (trade.Refusal != PlayerTradeResult.None || this.IsPushedBack(trade));
    }

    // Slot, item and units: the pushed item lacks the instance id and freshness of the one in the bag.
    private bool IsPushedBack(PlayerTradeView trade)
    {
        if (trade.MyGold != _gold || trade.MyLines.Count != _count)
        {
            return false;
        }

        for (int i = 0; i < _count; i++)
        {
            PlayerTradeLine pushed = trade.MyLines[i];
            PlayerTradeLine sent = _sent[i];
            if (pushed.BagSlot != sent.BagSlot || pushed.Item.ItemId != sent.Item.ItemId || pushed.Item.Quantity != sent.Item.Quantity)
            {
                return false;
            }
        }

        return true;
    }
}
