// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Clock;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The day/night clock at the top of the right-hand column.</summary>
internal sealed class ClockElement(HudSurface surface, DayNightClockWidget clock) : HudElementView
{
    internal override HudElement Element => HudElement.Clock;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        clock.DrawSkin(
            spriteBatch,
            f.Skin,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            f.World.AuthoritativeTimeHour,
            f.World.AuthoritativeIsNight,
            f.World.AuthoritativeNightEvent,
            f.World.AuthoritativeNightEventPhase);

    internal override void DrawGeometry(in HudFrame f) =>
        clock.DrawGeometry(
            f.Geometry,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            f.World.AuthoritativeTimeHour,
            f.World.AuthoritativeMoonPhase,
            f.World.AuthoritativeNightEvent,
            f.World.AuthoritativeNightEventPhase);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        clock.DrawText(
            spriteBatch,
            f.Fonts.Ui,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            f.World.AuthoritativeTimeHour,
            f.World.AuthoritativeIsNight,
            f.World.AuthoritativeDayNumber,
            f.World.AuthoritativeMoonPhase,
            f.World.AuthoritativeNightEvent,
            f.World.AuthoritativeNightEventPhase,
            f.World.LocalPlayerInterpolatedPosition / MathF.Max(1f, f.World.ChunkWorld.TileSize));
}
