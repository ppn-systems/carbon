// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Ui.Controls.Layout;

namespace Carbon.Desktop.Hud.Economy.PlayerTrade;

/// <summary>
/// The Lock button takes no press for a moment after its meaning changed under the pointer: my lock fell, or the partner
/// offers something else. What I change myself starts no pause.
/// </summary>
/// <param name="clock">Client clock.</param>
internal sealed class LockPause(TimeProvider clock)
{
    private readonly UiChangeGuard<int> _guard = new();
    private PlayerTradeView? _seen;
    private int _changes;

    /// <summary>Takes the trade as the window is about to show it.</summary>
    public void Watch(PlayerTradeView trade)
    {
        if (_seen is null || _seen.SessionId != trade.SessionId)
        {
            _guard.Forget();
        }
        else if ((_seen.MyLocked && !trade.MyLocked) || !IsSameOffer(_seen, trade))
        {
            _changes++;
        }

        _seen = trade;
        _guard.Show(_changes, this.Seconds);
    }

    /// <summary>Gets whether a press now is meant for what the button says.</summary>
    public bool TakesPress() => _guard.Takes(_changes, this.Seconds);

    private double Seconds => clock.GetElapsedTime(0L).TotalSeconds;

    // By content: a push builds new lists for the same offer.
    private static bool IsSameOffer(PlayerTradeView before, PlayerTradeView now)
    {
        if (before.TheirGold != now.TheirGold || before.TheirLines.Count != now.TheirLines.Count)
        {
            return false;
        }

        for (int i = 0; i < now.TheirLines.Count; i++)
        {
            if (now.TheirLines[i] != before.TheirLines[i])
            {
                return false;
            }
        }

        return true;
    }
}
