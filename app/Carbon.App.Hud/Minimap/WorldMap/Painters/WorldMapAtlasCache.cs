// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Land;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Data;

namespace Carbon.App.Hud.Minimap.WorldMap.Painters;

/// <summary>
/// The GPU terrain atlas of the expanded World Map (one texel per tile) and the drawing of its slots. It is fed from the
/// explored chunks, so regions stay visible after their chunks left streaming memory.
/// </summary>
internal sealed class WorldMapAtlasCache : IMinimapTextureSink, IDisposable
{
    private const int AtlasSize = WorldMapAtlasSlots.RingSize * Chunk2D.Size;

    private readonly IGraphicsDevice _device;
    private readonly WorldMapAtlasSlots _slots = new();
    private readonly UnknownDark _edges = new(WorldMapAtlasSlots.RingSize * WorldMapAtlasSlots.RingSize);
    private Texture2D? _atlas;
    private bool _disposed;

    public WorldMapAtlasCache(IGraphicsDevice device) => _device = device ?? throw new ArgumentNullException(nameof(device));

    /// <summary>Uploads before the batch opens, so a mid-batch flush never sees an overwritten slot.</summary>
    public void Prepare(ExploredChunks chunks, object? liveWorld, in WorldMapView view)
    {
        this.EnsureAtlas();
        if (_atlas is not null)
        {
            _ = _slots.Prepare(chunks, liveWorld, in view, this);
        }
    }

    /// <inheritdoc/>
    void IMinimapTextureSink.UploadChunk(int slotX, int slotY, ReadOnlySpan<byte> rgba)
    {
        _edges.Read((slotY * WorldMapAtlasSlots.RingSize) + slotX, rgba);
        _atlas?.SetData(rgba, slotX * Chunk2D.Size, slotY * Chunk2D.Size, Chunk2D.Size, Chunk2D.Size);
    }

    /// <summary>Draws the dark that stirs where the explored land ends, over the chunks in view.</summary>
    public void DrawStir(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapView view, in RectangleF clip)
    {
        (int minX, int minY, int maxX, int maxY) = view.VisibleChunks();
        for (int cy = minY; cy <= maxY; cy++)
        {
            for (int cx = minX; cx <= maxX; cx++)
            {
                int slot = this.SlotOf(cx, cy);
                if (slot >= 0)
                {
                    UnknownDark.Chunk chunk = new(
                        cx, cy, slot, this.SlotOf(cx - 1, cy), this.SlotOf(cx + 1, cy), this.SlotOf(cx, cy - 1), this.SlotOf(cx, cy + 1));
                    _edges.Draw(spriteBatch, skin, in chunk, in view, in clip);
                }
            }
        }
    }

    private int SlotOf(int chunkX, int chunkY) =>
        _slots.Holds(chunkX, chunkY, out int slotX, out int slotY) ? (slotY * WorldMapAtlasSlots.RingSize) + slotX : -1;

    public void Draw(SpriteBatch spriteBatch, in WorldMapView view, ColorRgba tint)
    {
        if (_atlas is null)
        {
            return;
        }

        (int minX, int minY, int maxX, int maxY) = view.VisibleChunks();
        Vector2 scale = new(view.PixelsPerTile, view.PixelsPerTile);
        for (int cy = minY; cy <= maxY; cy++)
        {
            for (int cx = minX; cx <= maxX; cx++)
            {
                if (!_slots.Holds(cx, cy, out int slotX, out int slotY))
                {
                    continue;
                }

                float tx0 = cx * Chunk2D.Size;
                float ty0 = cy * Chunk2D.Size;
                float x0 = MathF.Max(tx0, view.MinTileX);
                float y0 = MathF.Max(ty0, view.MinTileY);
                float x1 = MathF.Min(tx0 + Chunk2D.Size, view.MaxTileX);
                float y1 = MathF.Min(ty0 + Chunk2D.Size, view.MaxTileY);
                if (x1 <= x0 || y1 <= y0)
                {
                    continue;
                }

                RectangleF source = new((slotX * Chunk2D.Size) + (x0 - tx0), (slotY * Chunk2D.Size) + (y0 - ty0), x1 - x0, y1 - y0);
                spriteBatch.Draw(_atlas, view.Project(x0, y0), source, tint, 0f, Vector2.Zero, scale);
            }
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _atlas?.Dispose();
            _atlas = null;
            _disposed = true;
        }
    }

    private void EnsureAtlas()
    {
        if (_atlas is not null || _device.Gl is null || _disposed)
        {
            return;
        }

        _atlas = new Texture2D(
            _device.Gl,
            _device.StateCache,
            AtlasSize,
            AtlasSize,
            TextureFormat.Rgba8,
            TextureFilter.Nearest,
            TextureWrap.ClampToEdge);
        _slots.Clear();
    }
}
