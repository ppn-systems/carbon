// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Contracts.Items.Exchange;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>Watches the open requests and trades and ends those that may not go on.</summary>
internal sealed class PlayerTradeWatch(
    PlayerTradeService service,
    PlayerTradeTable trades,
    TradePairCheck pair,
    PlayerTradeRequestRule requests,
    IWorldClock clock)
{
    /// <summary>
    /// Expires unanswered requests and cancels trades whose players walked apart, died or entered combat. Call on the
    /// tick, under the world lock. Allocation-free.
    /// </summary>
    public void TickLocked()
    {
        const int MostClosedPerTick = 16;
        ulong now = clock.CurrentTick;
        int closed = 0;
        for (int i = 0; i < trades.Count && closed < MostClosedPerTick; i++)
        {
            ActivePlayerTrade trade = trades[i];
            PlayerTradeResult reason = this.CheckRunning(trade, now);
            if (reason != PlayerTradeResult.None)
            {
                service.Close(trade, reason);
                closed++;
                i--;
            }
        }

        requests.Forget(now);
    }

    private PlayerTradeResult CheckRunning(ActivePlayerTrade trade, ulong now) =>
        trade.Agreement.Phase != PlayerTradePhase.Requested ? pair.CheckAccepted(trade, now, out _, out _)
        : trade.Agreement.HasRequestExpired(now) ? PlayerTradeResult.TimedOut
        : PlayerTradeResult.None;
}
