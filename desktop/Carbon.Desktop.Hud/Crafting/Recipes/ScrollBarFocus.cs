// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>
/// Lets the keyboard scroll a list: the track above and below the thumb take the focus, and Enter on one is the click
/// that pages there.
/// </summary>
internal static class ScrollBarFocus
{
    public static void AddPages(HudFocusTargets targets, in RectangleF track, ScrollRange range)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(range);
        if (!range.IsScrollable)
        {
            return;
        }

        RectangleF thumb = UiScrollBar.ThumbRect(in track, range);
        targets.Add(new RectangleF(track.X, track.Y, track.Width, thumb.Y - track.Y));
        targets.Add(new RectangleF(track.X, thumb.Bottom, track.Width, track.Bottom - thumb.Bottom));
    }
}
