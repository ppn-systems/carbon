// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The land of the map: the plate and clouds of the unexplored, and the explored chunks over them.</summary>
internal sealed class WorldMapTerrainPainter : IDisposable
{
    private readonly WorldMapAtlasCache _atlas;

    public WorldMapTerrainPainter(IGraphicsDevice device) => _atlas = new WorldMapAtlasCache(device);

    /// <summary>Brings the atlas up to date; call it before a batch is open.</summary>
    public void Prepare(ExploredChunks chunks, object? liveWorld, in WorldMapView view) => _atlas.Prepare(chunks, liveWorld, in view);

    /// <summary>Draws the land; <paramref name="cloudSeconds"/> moves the clouds and stands still for a still map.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapLayout layout, in WorldMapView view, ExploredChunks chunks, float cloudSeconds)
    {
        skin.DrawFill(spriteBatch, in layout.MapViewport, MapColors.Plate);
        RectangleF land = new(layout.MapViewport.X, layout.MapViewport.Y, layout.MapViewport.Width, layout.MapStatusStrip.Y - layout.MapViewport.Y);
        FogClouds.Draw(spriteBatch, skin, in view, in land, cloudSeconds, chunks);
        _atlas.Draw(spriteBatch, in view, ColorRgba.White);
    }

    public void Dispose() => _atlas.Dispose();
}
