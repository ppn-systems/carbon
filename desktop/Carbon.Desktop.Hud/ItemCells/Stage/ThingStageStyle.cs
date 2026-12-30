// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.VectorArt.Items;

namespace Carbon.Desktop.Hud.ItemCells.Stage;

/// <summary>The settings a thing on a stage is drawn under.</summary>
/// <param name="Light">The renderer's quality, which decides whether there is a light at all.</param>
/// <param name="Sheen">How the thing's gear glows: still with Reduce Flashes.</param>
/// <param name="ReduceMotion">Whether the thing keeps its size.</param>
/// <param name="ReduceFlashes">Whether the flare is dimmed.</param>
internal readonly record struct ThingStageStyle(GraphicsQuality Light, GraphicsQuality Sheen, bool ReduceMotion, bool ReduceFlashes)
{
    /// <summary>The style of a window's stage under the player's settings.</summary>
    public static ThingStageStyle Of(in HudWindowFrame f, DisplaySettings display, GraphicsQuality inUse) =>
        new(f.Quality, ForgeSheen.QualityFor(display, inUse), f.ReduceMotion, display.ReduceFlashes);
}
