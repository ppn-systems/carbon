// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Labels;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>
/// Asks the open trader for new stock once its time is up. The server sends stock only when asked, and answers only
/// within its reach, which is shorter than the window's. A wandering trader does not restock: its window counts to its
/// departure.
/// </summary>
/// <param name="time">Client clock.</param>
internal sealed class TradeRestock(TimeProvider time)
{
    /// <summary>UI: how long a request for new stock may go unanswered before it is sent again.</summary>
    private static readonly TimeSpan s_retry = TimeSpan.FromSeconds(5);

    // Who was last asked, and when: an unanswered request is repeated, but not on every frame.
    private ulong _askedOf;
    private long _askedAt;

    /// <summary>Sends the request when it is due; call once a frame while the trader is open.</summary>
    public void Ask(IWorldTerrainView terrain, ITraderSession trading, TraderView active)
    {
        ulong trader = active.TraderNetworkId;
        if (!TradeWindowRules.BuysFromPlayers(active) || active.SecondsUntilRestock(time.GetUtcNow()) != 0 ||
            !StationNpcReach.IsWithin(terrain, trader, slackPx: 0f))
        {
            return;
        }

        bool justAsked = trader == _askedOf && time.GetElapsedTime(_askedAt) < s_retry;
        if (!justAsked && trading.TryOpen(trader))
        {
            _askedOf = trader;
            _askedAt = time.GetTimestamp();
        }
    }
}
