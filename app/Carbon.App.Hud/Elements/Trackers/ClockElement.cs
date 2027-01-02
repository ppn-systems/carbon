// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.Clock;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Trackers;

/// <summary>The day/night clock at the top of the right-hand column.</summary>
internal sealed class ClockElement(HudSurface surface, DayNightClockWidget clock, IWorldTerrainView terrain) : ElementView
{
    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f) =>
        clock.DrawSkin(
            spriteBatch,
            f.Skin,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            terrain.Sky.TimeHour,
            terrain.Sky.IsNight,
            terrain.Sky.NightEvent,
            terrain.Sky.NightEventPhase);

    internal override void DrawGeometry(in ElementFrame f) =>
        clock.DrawGeometry(
            f.Geometry,
            f.ViewportWidth,
            surface.Settings.Display.ShowMinimap,
            terrain.Sky.TimeHour,
            terrain.Sky.MoonPhase,
            terrain.Sky.NightEvent,
            terrain.Sky.NightEventPhase,
            f.Skin.Mood);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) =>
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
            terrain.LocalPlayerInterpolatedPosition / MathF.Max(1f, terrain.ChunkWorld.TileSize),
            f.Skin.Mood);
}
