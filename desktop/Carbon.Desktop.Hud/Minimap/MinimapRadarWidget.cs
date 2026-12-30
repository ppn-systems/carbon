// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// Minimap in the right-hand HUD column (<see cref="HudColumnLayout"/>, under the clock and clear of the status-effect strip).
/// Terrain comes from <see cref="MinimapTerrainCache"/>: one GL atlas texel per tile, a chunk is baked when it first
/// enters the view and re-baked only when the session reports it dirty. Markers come from
/// <see cref="MinimapIconCollector"/> (villages, traders, blacksmiths, players and monsters already in the AoI). The
/// player is a facing arrow at the centre, north is marked on the top edge, and the mouse wheel over the map zooms.
/// Steady-state frames allocate nothing: buffers are reused and text is formatted into stack spans.
/// </summary>
internal sealed class MinimapRadarWidget : IMinimapTextureSink, IDisposable
{
    /// <summary>Chunk bakes allowed per frame, so a teleport spreads its work over a few frames.</summary>
    internal const int MaxBakesPerFrame = 3;

    private const int WashSegments = 48;

    private static readonly ColorRgba s_mapBackground = MapColors.Plate;

    private readonly MinimapTerrainCache _cache = new();
    private readonly MinimapOverlayPainter _overlay = new();
    private readonly IGraphicsDevice _device;
    private Texture2D? _atlas;
    private ChunkWorld2D? _boundWorld;
    private IVectorArtLibrary? _boundArt;
    private MinimapView _view;

    /// <summary>Gets or sets the party pings marked on the radar (ADR-122).</summary>
    public IReadOnlyList<PartyPingView> Pings { get; set; } = [];

    /// <summary>Gets or sets the party whose members are marked (ADR-101).</summary>
    public PartyView? Party { get; set; }

    /// <summary>Gets or sets the explored map, whose places the radar marks as seen.</summary>
    public ExploredChunks? Explored { get; set; }

    private int _zoomLevel = MinimapView.DefaultZoomLevel;
    private bool _disposed;

    public MinimapRadarWidget(IGraphicsDevice device) => _device = device ?? throw new ArgumentNullException(nameof(device));

    /// <summary>Re-bakes chunk <c>(chunkX, chunkY)</c> the next time it is visible (terrain changed).</summary>
    public void InvalidateChunk(int chunkX, int chunkY) => _cache.Invalidate(chunkX, chunkY);

    /// <summary>Gets the tile under <paramref name="canvasPos"/> of the radar as last drawn.</summary>
    public (int TileX, int TileY) TileAt(Vector2 canvasPos) =>
        ((int)MathF.Floor(_view.MinTileX + ((canvasPos.X - _view.MapRect.X) / MathF.Max(0.001f, _view.PixelsPerTile))),
         (int)MathF.Floor(_view.MinTileY + ((canvasPos.Y - _view.MapRect.Y) / MathF.Max(0.001f, _view.PixelsPerTile))));

    /// <summary>Returns whether <paramref name="mousePos"/> is over the map.</summary>
    public static bool ContainsPoint(Vector2 mousePos, int viewportWidth, float columnInset = 0f) =>
        MinimapDisc.Contains(HudColumnLayout.GetMinimapMapRect(viewportWidth, columnInset), mousePos);

    /// <summary>Gets or sets how far the column is pushed down for a notice above the minimap (<see cref="HudColumnLayout.GetMinimapFrameRect"/>).</summary>
    public float ColumnInset { get; set; }

    /// <summary>Zooms in (<paramref name="steps"/> &gt; 0) or out when the cursor is over the map.</summary>
    /// <returns>Whether the map consumed the wheel.</returns>
    public bool TryZoom(Vector2 mousePos, int steps, int viewportWidth)
    {
        if (steps == 0 || !ContainsPoint(mousePos, viewportWidth, this.ColumnInset))
        {
            return false;
        }

        _zoomLevel = Math.Clamp(_zoomLevel - steps, 0, MinimapView.ZoomLevelCount - 1);
        return true;
    }

    /// <inheritdoc/>
    void IMinimapTextureSink.UploadChunk(int slotX, int slotY, ReadOnlySpan<byte> rgba) =>
        _atlas?.SetData(rgba, slotX * Chunk2D.Size, slotY * Chunk2D.Size, Chunk2D.Size, Chunk2D.Size);

    /// <summary>Pass 1: the round map background and the cached terrain chunks.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldTerrainView world,
        IVectorArtLibrary? art,
        int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        RectangleF map = HudColumnLayout.GetMinimapMapRect(viewportWidth, this.ColumnInset);
        int strips = MinimapDisc.StripCount(in map);
        for (int i = 0; i < strips; i++)
        {
            skin.DrawFill(spriteBatch, MinimapDisc.Strip(in map, i), s_mapBackground);
        }

        ChunkWorld2D chunkWorld = world.ChunkWorld;
        if (!ReferenceEquals(chunkWorld, _boundWorld) || !ReferenceEquals(art, _boundArt))
        {
            _cache.Clear();
            _boundWorld = chunkWorld;
            _boundArt = art;
        }

        _view = MinimapView.Create(world.LocalPlayerInterpolatedPosition, chunkWorld.TileSize, _zoomLevel, map);
        this.EnsureAtlas();
        if (_atlas is null)
        {
            return;
        }

        (int MinX, int MinY, int MaxX, int MaxY) range = _view.VisibleChunks();
        _ = _cache.Prepare(chunkWorld, art, range, this, MaxBakesPerFrame);

        float minTx = _view.MinTileX;
        float minTy = _view.MinTileY;
        float maxTx = minTx + (_view.RadiusTiles * 2f);
        float maxTy = minTy + (_view.RadiusTiles * 2f);
        ColorRgba tint = MinimapDaylight.Tint(world.Sky.TimeHour);
        for (int cy = range.MinY; cy <= range.MaxY; cy++)
        {
            for (int cx = range.MinX; cx <= range.MaxX; cx++)
            {
                if (!_cache.TryGetSlot(cx, cy, out int slotX, out int slotY))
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

                this.DrawChunk(spriteBatch, in map, new RectangleF(x0, y0, x1 - x0, y1 - y0), new Vector2((slotX * Chunk2D.Size) - tx0, (slotY * Chunk2D.Size) - ty0), tint);
            }
        }
    }

    // One chunk's part of the view, cut strip by strip to the circle. The atlas offset turns a tile into its texel.
    private void DrawChunk(SpriteBatch spriteBatch, in RectangleF map, RectangleF tiles, Vector2 atlasOffset, ColorRgba tint)
    {
        float ppt = _view.PixelsPerTile;
        Vector2 min = _view.Project(tiles.X, tiles.Y);
        Vector2 max = _view.Project(tiles.Right, tiles.Bottom);
        int first = Math.Max(0, (int)MathF.Floor((min.Y - map.Y) / MinimapDisc.StripHeight));
        int last = Math.Min(MinimapDisc.StripCount(in map) - 1, (int)MathF.Floor((max.Y - map.Y) / MinimapDisc.StripHeight));
        for (int i = first; i <= last; i++)
        {
            RectangleF strip = MinimapDisc.Strip(in map, i);
            float left = MathF.Max(min.X, strip.X);
            float right = MathF.Min(max.X, strip.Right);
            float top = MathF.Max(min.Y, strip.Y);
            float bottom = MathF.Min(max.Y, strip.Bottom);
            if (right <= left || bottom <= top)
            {
                continue;
            }

            RectangleF source = new(
                atlasOffset.X + _view.MinTileX + ((left - map.X) / ppt),
                atlasOffset.Y + _view.MinTileY + ((top - map.Y) / ppt),
                (right - left) / ppt,
                (bottom - top) / ppt);
            spriteBatch.Draw(_atlas!, new Vector2(left, top), source, tint, 0f, Vector2.Zero, new Vector2(ppt, ppt));
        }
    }

    /// <summary>Pass 2: markers, pins, navigation arrows, the player's facing arrow, the north badge and the map border.</summary>
    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        ulong lockedTargetNetworkId,
        IVectorArtLibrary? art,
        int viewportWidth,
        MapPins? pins = null,
        WayMarker? way = null,
        MapLook look = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        RectangleF map = HudColumnLayout.GetMinimapMapRect(viewportWidth, this.ColumnInset);
        ColorRgba wash = MinimapDaylight.Wash(world.Sky.TimeHour);
        if (wash.A > 0)
        {
            batch.FillCircle(map.Center, map.Width * 0.5f, wash, WashSegments);
        }

        _overlay.Seen = this.Explored?.Landmarks;
        _overlay.Draw(batch, in _view, world, lockedTargetNetworkId, art, in map, this.Party, this.Pings, pins, way, in look);
        MinimapBezelPainter.DrawGeometry(batch, in map);
    }

    /// <summary>Pass 3: the north letter on the top edge.</summary>
    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        RectangleF map = HudColumnLayout.GetMinimapMapRect(viewportWidth, this.ColumnInset);
        MinimapBezelPainter.DrawText(spriteBatch, fonts.Ui, in map);
    }

    /// <summary>Formats tile coordinates as <c>"X, Y"</c> into <paramref name="buffer"/> without allocating.</summary>
    internal static ReadOnlySpan<char> FormatCoordinates(int tileX, int tileY, Span<char> buffer)
    {
        int xLen = NumberText.Ungrouped(tileX, buffer);
        if (xLen == 0 || xLen + 2 >= buffer.Length)
        {
            return [];
        }

        buffer[xLen] = ',';
        buffer[xLen + 1] = ' ';
        int yLen = NumberText.Ungrouped(tileY, buffer[(xLen + 2)..]);
        return yLen > 0
            ? buffer[..(xLen + 2 + yLen)]
            : [];
    }

    /// <inheritdoc/>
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
            MinimapTerrainCache.AtlasSize,
            MinimapTerrainCache.AtlasSize,
            TextureFormat.Rgba8,
            TextureFilter.Nearest,
            TextureWrap.ClampToEdge);
        _cache.Clear();
    }
}
