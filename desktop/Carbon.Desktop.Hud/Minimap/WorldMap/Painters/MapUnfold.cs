// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>How far the sheet of a map has lain open, by the time since it was opened.</summary>
internal static class MapUnfold
{
    public const float Seconds = 0.22f;

    /// <summary>
    /// Gets how much of each half has moved off the plot: 0 as the map opens, 1 once it lies open. A still map lies open
    /// at once.
    /// </summary>
    public static float Open(float sinceOpened, bool still) =>
        still || sinceOpened >= Seconds ? 1f : UiMotion.EaseOutCubic(sinceOpened / Seconds);
}
