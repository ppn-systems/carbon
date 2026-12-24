// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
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

    private readonly AskFirst<(byte Tier, int X, int Y)> _giveUp = new(ConfirmWindow.TotalSeconds);

    /// <summary>Gets whether Give up waits for its second click.</summary>
    public bool IsConfirmingGiveUp(DateTimeOffset now) => _giveUp.IsAsking(Seconds(now));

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
            _giveUp.Reset();
            _ = dig();
        }
        else if (TreasureTrackerWidget.GiveUpRect(canvasWidth, top).Contains(mouse))
        {
            if (_giveUp.Press((hunt.Tier, hunt.CentreX, hunt.CentreY), Seconds(now)))
            {
                _ = giveUp();
            }
        }

        return true;
    }

    private static double Seconds(DateTimeOffset now) => now.ToUnixTimeMilliseconds() / 1000.0;
}
