// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.Activities.Runs;

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>Abandoning spends the day's turn, so the first press asks and only a second one abandons.</summary>
internal sealed class AbandonConfirm
{
    private readonly AskFirst<byte> _ask = new();

    /// <summary>Takes a press on the abandon button of <paramref name="slotIndex"/>.</summary>
    /// <returns><see langword="true"/> when the request went out.</returns>
    public bool Press(IBountySession bounties, byte? asked, byte slotIndex, (int X, int Y) tile, double now)
    {
        ArgumentNullException.ThrowIfNull(bounties);

        // The board is what shows the question: once it dropped it, the answer starts over.
        if (asked != slotIndex)
        {
            _ask.Reset();
        }

        if (!_ask.Press(slotIndex, now))
        {
            bounties.AskAbandon(slotIndex);
            return false;
        }

        bounties.AskAbandon(null);
        return bounties.TryAbandon(slotIndex, tile.X, tile.Y);
    }
}
