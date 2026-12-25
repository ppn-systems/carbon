// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// Places the night lights of the houses in view (ADR-041): warm light spilling from each door, light from the lit
/// windows (at most <see cref="MaxWindowLights"/> a house), or a soft glow over the room where no window can carry it (by
/// day, in the cut-away house, on a house without windows), and the hearth or forge fire at its stove.
/// </summary>
internal sealed class HouseLights(float tileSize, HousesInView houses, HouseFrontLayout fronts, RoofOpacity opacity)
{
    /// <summary>UI: most window lights per house.</summary>
    internal const int MaxWindowLights = 3;

    private const float CullMargin = 160f; // a room just off screen still lights its edge

    private static readonly ColorRgba s_warm = new(255, 186, 104);
    private static readonly ColorRgba s_fire = new(255, 140, 60);

    private readonly List<int> _used = new(32);

    /// <summary>Adds the lights of the rooms in view.</summary>
    /// <param name="lights">Light list the frame collects into.</param>
    /// <param name="minX">View left edge.</param>
    /// <param name="minY">View top edge.</param>
    /// <param name="maxX">View right edge.</param>
    /// <param name="maxY">View bottom edge.</param>
    /// <param name="time">Animation time in seconds (fire flicker).</param>
    /// <param name="night">Night strength, 0..1.</param>
    public void Collect(List<PointLight> lights, float minX, float minY, float maxX, float maxY, float time, float night)
    {
        ArgumentNullException.ThrowIfNull(lights);
        _used.Clear();
        for (int i = 0; i < houses.BuildingCount; i++)
        {
            _used.Add(0);
        }

        for (int i = 0; i < houses.RoomCount; i++)
        {
            RoofRoom room = houses.Room(i);
            float rx0 = room.MinX * tileSize;
            float ry0 = room.MinY * tileSize;
            float rx1 = (room.MaxX + 1) * tileSize;
            float ry1 = (room.MaxY + 1) * tileSize;
            if (rx1 + CullMargin < minX || rx0 - CullMargin > maxX || ry1 + CullMargin < minY || ry0 - CullMargin > maxY)
            {
                continue;
            }

            Vector2 centre = new((rx0 + rx1) * 0.5f, (ry0 + ry1) * 0.5f);
            float span = MathF.Max(rx1 - rx0, ry1 - ry0);
            int building = houses.BuildingOf(i);
            int atWindows = night > FacadeRenderer.LitAt && !opacity.IsCutAway(building)
                ? this.AddWindowLights(lights, i, MaxWindowLights - _used[building])
                : 0;
            _used[building] += atWindows;
            if (atWindows == 0)
            {
                lights.Add(new PointLight(centre, span * 0.75f, s_warm, 0.3f));
            }

            if (room.DoorX != int.MinValue)
            {
                Vector2 door = new((room.DoorX + 0.5f) * tileSize, (room.DoorY + 0.5f) * tileSize);
                lights.Add(new PointLight(door + (Vector2.Normalize(door - centre + new Vector2(0f, 0.01f)) * tileSize * 0.8f), 72f, s_warm, 0.75f));
            }

            if (room.StoveX != int.MinValue)
            {
                Vector2 stove = new((room.StoveX + 0.5f) * tileSize, (room.StoveY + 0.5f) * tileSize);
                float flicker = 0.82f + (0.12f * MathF.Sin((time * 9f) + stove.X)) + (0.06f * MathF.Sin((time * 23f) + stove.Y));
                bool forge = room.Emblem == RoofEmblem.Anvil;
                lights.Add(new PointLight(stove, forge ? 130f : 84f, forge ? s_fire : s_warm, (forge ? 0.95f : 0.7f) * flicker));
            }
        }
    }

    /// <summary>Adds the light of up to <paramref name="budget"/> lit windows of a room and returns how many it added.</summary>
    public int AddWindowLights(List<PointLight> lights, int room, int budget)
    {
        ReadOnlySpan<HouseFrontLayout.Window> windows = fronts.WindowsOf(room);
        int added = 0;
        for (int i = 0; i < windows.Length && added < budget; i++)
        {
            if (!windows[i].Dark)
            {
                lights.Add(new PointLight(new Vector2(windows[i].X, windows[i].Y + 6f), 56f, s_warm, 0.55f));
                added++;
            }
        }

        return added;
    }
}
