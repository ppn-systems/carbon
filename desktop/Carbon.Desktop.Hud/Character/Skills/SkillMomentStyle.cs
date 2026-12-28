// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>What the player's settings let a moment of a skill window do.</summary>
/// <param name="ReduceMotion">Nothing swells or grows.</param>
/// <param name="ReduceFlashes">Flares are faint.</param>
/// <param name="Rings">Rings are drawn; not on the Low preset.</param>
/// <param name="IsSingleplayer">Whether the current world is a singleplayer world.</param>
internal readonly record struct SkillMomentStyle(bool ReduceMotion, bool ReduceFlashes, bool Rings, bool IsSingleplayer = false)
{
    /// <summary>Reads the style from the settings and the quality the HUD draws with.</summary>
    public static SkillMomentStyle Of(HudSurface surface, bool reduceMotion) =>
        new(reduceMotion, surface.Settings.Display.ReduceFlashes, surface.QualityInUse != GraphicsQuality.Low, surface.State.IsSingleplayer);
}
