// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.App.Hud.Minimap.WorldMap.Painters;

/// <summary>The land of the map: the paper, and the explored chunks painted on it.</summary>
internal sealed class WorldMapTerrainPainter : IDisposable
{
    private static readonly ColorRgba s_sunless = new(172, 182, 212, 255);

    private readonly WorldMapAtlasCache _atlas;

    public WorldMapTerrainPainter(IGraphicsDevice device) => _atlas = new WorldMapAtlasCache(device);

    /// <summary>Brings the atlas up to date; call it before a batch is open.</summary>
    public void Prepare(ExploredChunks chunks, object? liveWorld, in WorldMapView view) => _atlas.Prepare(chunks, liveWorld, in view);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapLayout layout, in WorldMapView view)
    {
        RectangleF land = new(layout.MapViewport.X, layout.MapViewport.Y, layout.MapViewport.Width, layout.MapStatusStrip.Y - layout.MapViewport.Y);
        WorldMapPaperPainter.Draw(spriteBatch, skin, in view, in layout.MapViewport, in land);
        UnderworldMood mood = skin.Mood;
        _atlas.Draw(spriteBatch, in view, ColorRgba.MixOpaque(ColorRgba.White, s_sunless, mood.Depth));
        if (!mood.IsNeutral)
        {
            _atlas.DrawStir(spriteBatch, skin, in view, in land);
        }
    }

    public void Dispose() => _atlas.Dispose();
}
