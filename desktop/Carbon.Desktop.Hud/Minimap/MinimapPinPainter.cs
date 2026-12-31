// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>The player's own marks on the minimap: the pins and the death cross low, the way to the guided one on top.</summary>
internal static class MinimapPinPainter
{
    /// <summary>Draws the death cross and the pins that are not being walked to.</summary>
    public static void DrawPins(GeometryBatch batch, in MinimapView view, MapPins pins, WayMarker way)
    {
        if (way.LastDeathTile is (float dtx, float dty))
        {
            Vector2 dp = view.Project(dtx, dty);
            if (MinimapIconCollector.IsInsideCircle(in view, dp, 5f))
            {
                MapPinGlyphs.DrawDeathMarker(batch, dp, 4.4f);
            }
        }

        ReadOnlyCollection<MapPinEntry> all = pins.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Id != way.ActivePinId)
            {
                Draw(batch, in view, all[i], isActiveRoute: false);
            }
        }
    }

    /// <summary>Draws the pin being walked to, or the arrow on the rim while it is off the map.</summary>
    public static void DrawGuide(GeometryBatch batch, in MinimapView view, IWorldTerrainView terrain, MapPins pins, WayMarker way, in RectangleF map, float animTime)
    {
        ReadOnlyCollection<MapPinEntry> all = pins.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Id == way.ActivePinId)
            {
                Draw(batch, in view, all[i], isActiveRoute: true);
            }
        }

        // Clamp the arrow along the minimap inner border when the target is outside the view.
        if (way.TryGetTarget(out MapNavigationTarget target) && target.OtherWorldId is null &&
            !MinimapIconCollector.IsInsideCircle(in view, view.Project(target.TileX, target.TileY), 7f))
        {
            Vector2 playerTile = terrain.LocalPlayerInterpolatedPosition / MathF.Max(1f, terrain.ChunkWorld.TileSize);
            Vector2 delta = new(target.TileX - playerTile.X, target.TileY - playerTile.Y);
            Vector2 dir = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : new Vector2(0f, -1f);
            float pulse = 7.2f + (0.8f * MathF.Sin(animTime * 5f));
            MapPinGlyphs.DrawDirectionArrow(batch, map.Center + (dir * ((map.Width * 0.5f) - 9f)), dir, pulse, MapPinGlyphs.GetPinColor(target.Icon));
        }
    }

    private static void Draw(GeometryBatch batch, in MinimapView view, MapPinEntry pin, bool isActiveRoute)
    {
        Vector2 at = view.Project(pin.TileX, pin.TileY);
        if (MinimapIconCollector.IsInsideCircle(in view, at, 5f))
        {
            MapPinGlyphs.DrawPin(batch, at, pin.Icon, 5.2f, isActiveRoute);
        }
    }
}
