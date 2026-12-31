// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>What a map needs to know of the frame it is drawn in.</summary>
/// <param name="Seconds">The animation time.</param>
/// <param name="Still">Whether rings and the map's own movement hold still: Reduce Motion, Reduce Flashes or Low graphics.</param>
/// <param name="Fade">The alpha of the window's open and close transition.</param>
internal readonly record struct MapLook(float Seconds, bool Still, float Fade = 1f)
{
    /// <summary>Gets the time that moving things are drawn at: none for a still map.</summary>
    public float Motion => this.Still ? 0f : this.Seconds;

    /// <summary>Gets whether <paramref name="display"/> or the quality in use holds the map still.</summary>
    public static bool IsStill(DisplaySettings display, GraphicsQuality quality) =>
        display.ReduceMotion || display.ReduceFlashes || quality == GraphicsQuality.Low;
}
