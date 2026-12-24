// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Bounties;

namespace Carbon.Desktop.Gameplay.Bounties;

/// <summary>Abandoning spends the day's turn, so the first press asks and only a second one abandons.</summary>
internal sealed class AbandonConfirm
{
    /// <summary>A second press sooner than this is the same double click and does nothing.</summary>
    public const double MinSeconds = 0.4;

    private double _askedAt;

    /// <summary>Takes a press on the abandon button of <paramref name="slotIndex"/>.</summary>
    /// <returns><see langword="true"/> when the request went out.</returns>
    public bool Press(IBountySession bounties, byte? asked, byte slotIndex, (int X, int Y) tile, double now)
    {
        ArgumentNullException.ThrowIfNull(bounties);
        if (asked != slotIndex)
        {
            _askedAt = now;
            bounties.AskAbandon(slotIndex);
            return false;
        }

        if (now - _askedAt < MinSeconds)
        {
            return false;
        }

        bounties.AskAbandon(null);
        return bounties.TryAbandon(slotIndex, tile.X, tile.Y);
    }
}
