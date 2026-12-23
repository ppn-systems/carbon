// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Desktop.Hud.Treasure;

namespace Carbon.Desktop.Gameplay.Treasure;

/// <summary>
/// Clicks on the treasure tracker (ADR-088). Giving up loses the hunt and the map, so it takes a second click within
/// <see cref="ConfirmWindow"/>.
/// </summary>
internal sealed class TreasureInteraction
{
    /// <summary>How long the second click may take.</summary>
    public static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(3);

    private DateTimeOffset _confirmUntil;

    /// <summary>Gets whether Give up waits for its second click.</summary>
    public bool IsConfirmingGiveUp(DateTimeOffset now) => now < _confirmUntil;

    /// <summary>Uses a click at canvas position <paramref name="mouse"/>; <see langword="true"/> when the tracker took it.</summary>
    public bool HandleClick(
        Vector2 mouse,
        int canvasWidth,
        float top,
        in TreasureView hunt,
        DateTimeOffset now,
        Func<bool> dig,
        Func<bool> giveUp)
    {
        if (!hunt.IsShown || !TreasureTrackerWidget.Rect(canvasWidth, top).Contains(mouse))
        {
            return false;
        }

        if (!hunt.IsHunting)
        {
            return true;
        }

        if (TreasureTrackerWidget.DigRect(canvasWidth, top).Contains(mouse))
        {
            _confirmUntil = default;
            _ = dig();
        }
        else if (TreasureTrackerWidget.GiveUpRect(canvasWidth, top).Contains(mouse))
        {
            if (this.IsConfirmingGiveUp(now))
            {
                _confirmUntil = default;
                _ = giveUp();
            }
            else
            {
                _confirmUntil = now + ConfirmWindow;
            }
        }

        return true;
    }
}
