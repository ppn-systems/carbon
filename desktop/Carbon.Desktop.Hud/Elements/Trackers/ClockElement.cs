// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Status.Clock;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The day/night clock at the top of the right-hand column.</summary>
internal sealed class ClockElement(HudSurface surface, DayNightClockWidget clock, IWorldTerrainView terrain) : HudElementView
{
    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        clock.DrawSkin(
            spriteBatch,
            f.Skin,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            terrain.Sky.TimeHour,
            terrain.Sky.IsNight,
            terrain.Sky.NightEvent,
            terrain.Sky.NightEventPhase);

    internal override void DrawGeometry(in HudFrame f) =>
        clock.DrawGeometry(
            f.Geometry,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            terrain.Sky.TimeHour,
            terrain.Sky.MoonPhase,
            terrain.Sky.NightEvent,
            terrain.Sky.NightEventPhase);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        clock.DrawText(
            spriteBatch,
            f.Fonts.Ui,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            terrain.Sky.TimeHour,
            terrain.Sky.IsNight,
            terrain.Sky.DayNumber,
            terrain.Sky.MoonPhase,
            terrain.Sky.NightEvent,
            terrain.Sky.NightEventPhase,
            terrain.LocalPlayerInterpolatedPosition / MathF.Max(1f, terrain.ChunkWorld.TileSize));
}
