// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Status.Clock;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The day/night clock at the top of the right-hand column.</summary>
internal sealed class ClockElement(HudSurface surface, DayNightClockWidget clock) : HudElementView
{
    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        clock.DrawSkin(
            spriteBatch,
            f.Skin,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            f.World.Sky.TimeHour,
            f.World.Sky.IsNight,
            f.World.Sky.NightEvent,
            f.World.Sky.NightEventPhase);

    internal override void DrawGeometry(in HudFrame f) =>
        clock.DrawGeometry(
            f.Geometry,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            f.World.Sky.TimeHour,
            f.World.Sky.MoonPhase,
            f.World.Sky.NightEvent,
            f.World.Sky.NightEventPhase);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        clock.DrawText(
            spriteBatch,
            f.Fonts.Ui,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            f.World.Sky.TimeHour,
            f.World.Sky.IsNight,
            f.World.Sky.DayNumber,
            f.World.Sky.MoonPhase,
            f.World.Sky.NightEvent,
            f.World.Sky.NightEventPhase,
            f.World.LocalPlayerInterpolatedPosition / MathF.Max(1f, f.World.ChunkWorld.TileSize));
}
