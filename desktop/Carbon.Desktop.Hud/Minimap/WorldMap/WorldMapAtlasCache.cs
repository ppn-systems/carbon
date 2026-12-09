// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// Lazy GPU terrain atlas (<c>32x32</c> chunk slots = <c>1024x1024</c> RGBA texels) backing the expanded World Map modal.
/// Pulls explored chunk pixels directly from <see cref="ExploredMapArchive"/> so regions remain visible even after
/// chunks leave active streaming memory.
/// </summary>
internal sealed class WorldMapAtlasCache : IDisposable
{
    public const int RingSize = 64;
    public const int AtlasSize = RingSize * Chunk2D.Size;
    private const int MaxUploadsPerFrame = 24;
    private const long NoChunk = long.MinValue;

    private readonly IGraphicsDevice _device;
    private readonly long[] _slotKeys = new long[RingSize * RingSize];
    private readonly int[] _slotVersions = new int[RingSize * RingSize];
    private Texture2D? _atlas;
    private ChunkWorld2D? _boundWorld;
    private int _boundArchiveResetVersion;
    private bool _disposed;

    public WorldMapAtlasCache(IGraphicsDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        Array.Fill(_slotKeys, NoChunk);
    }

    /// <summary>Uploads stale or evicted explored chunks before opening <see cref="SpriteBatch"/> so mid-batch flushes never observe overwritten slot pixels.</summary>
    public void PrepareAtlas(ExploredMapArchive archive, ChunkWorld2D? liveWorld, in WorldMapView view)
    {
        this.EnsureAtlas();
        if (_atlas is null)
        {
            return;
        }

        if (!ReferenceEquals(_boundWorld, liveWorld) || _boundArchiveResetVersion != archive.BindVersion)
        {
            Array.Fill(_slotKeys, NoChunk);
            Array.Clear(_slotVersions);
            _boundWorld = liveWorld;
            _boundArchiveResetVersion = archive.BindVersion;
        }

        (int minX, int minY, int maxX, int maxY) = view.VisibleChunks();
        int uploaded = 0;

        for (int cy = minY; cy <= maxY; cy++)
        {
            for (int cx = minX; cx <= maxX; cx++)
            {
                if (!archive.TryGetChunkSnapshot(cx, cy, out ExploredChunkSnapshot? snap) || snap is null)
                {
                    continue;
                }

                int slotX = cx & (RingSize - 1);
                int slotY = cy & (RingSize - 1);
                int slot = (slotY * RingSize) + slotX;
                long key = Chunk2D.PackKey(cx, cy);

                if (_slotKeys[slot] != key || _slotVersions[slot] != snap.BakeVersion)
                {
                    if (uploaded >= MaxUploadsPerFrame)
                    {
                        return;
                    }

                    _atlas.SetData(snap.RgbaPixels, slotX * Chunk2D.Size, slotY * Chunk2D.Size, Chunk2D.Size, Chunk2D.Size);
                    _slotKeys[slot] = key;
                    _slotVersions[slot] = snap.BakeVersion;
                    uploaded++;
                }
            }
        }
    }

    public void DrawExploredTerrain(
        SpriteBatch spriteBatch,
        ChunkWorld2D? liveWorld,
        in WorldMapView view)
    {
        if (_atlas is null)
        {
            return;
        }

        (int minX, int minY, int maxX, int maxY) = view.VisibleChunks();
        float minTx = view.MinTileX;
        float maxTx = view.MaxTileX;
        float minTy = view.MinTileY;
        float maxTy = view.MaxTileY;
        float ppt = view.PixelsPerTile;

        ColorRgba exploredDimmed = new(176, 184, 198, 255);
        ColorRgba liveTint = ColorRgba.White;

        for (int cy = minY; cy <= maxY; cy++)
        {
            for (int cx = minX; cx <= maxX; cx++)
            {
                int slotX = cx & (RingSize - 1);
                int slotY = cy & (RingSize - 1);
                int slot = (slotY * RingSize) + slotX;
                long key = Chunk2D.PackKey(cx, cy);
                if (_slotKeys[slot] != key)
                {
                    continue;
                }

                float tx0 = cx * Chunk2D.Size;
                float ty0 = cy * Chunk2D.Size;
                float x0 = MathF.Max(tx0, minTx);
                float y0 = MathF.Max(ty0, minTy);
                float x1 = MathF.Min(tx0 + Chunk2D.Size, maxTx);
                float y1 = MathF.Min(ty0 + Chunk2D.Size, maxTy);
                if (x1 <= x0 || y1 <= y0)
                {
                    continue;
                }

                bool isLive = liveWorld is not null && liveWorld.TryGetChunk(cx, cy, out _);
                RectangleF source = new((slotX * Chunk2D.Size) + (x0 - tx0), (slotY * Chunk2D.Size) + (y0 - ty0), x1 - x0, y1 - y0);
                spriteBatch.Draw(_atlas, view.Project(x0, y0), source, isLive ? liveTint : exploredDimmed, 0f, Vector2.Zero, new Vector2(ppt, ppt));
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
        Array.Fill(_slotKeys, NoChunk);
    }
}
