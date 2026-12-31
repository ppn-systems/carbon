// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>The strip at the foot of the map: what is under the cursor, and at its right end how far a length is.</summary>
internal sealed class WorldMapStatusPainter
{
    private static readonly ColorRgba s_scaleBar = new(236, 228, 208, 255);
    private static readonly ColorRgba s_scaleRim = new(15, 23, 42, 255);

    private const float BarHeight = 4f;
    private const float EndInset = 12f;
    private const float LabelRoom = 72f;

    private static readonly string[] s_zoneKeys =
    [
        "world_map.zone_heartland",
        "world_map.zone_frontier",
        "world_map.zone_outer_wilds",
        "world_map.zone_endgame",
    ];

    private readonly CachedLabel<(int X, int Y, byte Biome, byte Zone, bool Explored, bool IsProc, int Version)> _readout = new();
    // One label for each length the bar takes, so a zoom crossing from one to the next and back writes none anew.
    private readonly CachedText?[] _scaleTexts = new CachedText?[32];

    /// <summary>Picks the scale bar's length in tiles: the power of two that draws between 60 and 140 pixels.</summary>
    public static int ScaleBarTiles(float pixelsPerTile)
    {
        int tiles = 8;
        while (tiles < 4096 && tiles * pixelsPerTile < 60f)
        {
            tiles *= 2;
        }

        return tiles;
    }

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapLayout layout) =>
        skin.DrawFill(spriteBatch, in layout.MapStatusStrip, MapColors.Plate);

    public static void DrawGeometry(GeometryBatch batch, in WorldMapLayout layout, in WorldMapView view)
    {
        RectangleF bar = ScaleBarRect(in layout, ScaleBarTiles(view.PixelsPerTile) * view.PixelsPerTile);
        batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 2f), s_scaleRim);
        batch.FillRectangle(in bar, s_scaleBar);
        batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 3f, 2f, bar.Height + 6f), s_scaleBar);
        batch.FillRectangle(new RectangleF(bar.Right - 1f, bar.Y - 3f, 2f, bar.Height + 6f), s_scaleBar);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldTerrainView terrain,
        ExploredChunks chunks,
        WorldMapUiState state,
        in WorldMapLayout layout,
        in WorldMapView view,
        in WorldMapPlot plot,
        Vector2 mouse)
    {
        Vector2 at = new(layout.MapStatusStrip.X + UiMetrics.Space2, layout.MapStatusStrip.Y + 5f);
        int tiles = ScaleBarTiles(view.PixelsPerTile);
        RectangleF bar = ScaleBarRect(in layout, tiles * view.PixelsPerTile);
        float room = bar.X - LabelRoom - UiMetrics.Space2 - at.X;
        bool under = plot.Contains(mouse, 2f);
        if (under)
        {
            string readout = this.Readout(terrain, chunks, view.ScreenToTile(mouse), out _);
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, fonts.Ui, readout, at, room, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
        else if (state.ArmedPinIcon is not null)
        {
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, fonts.Ui, GameText.Get("world_map.place_hint"), at, room, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }

        UiText.DrawCenteredText(
            spriteBatch,
            fonts.Numeric,
            this.ScaleText(tiles).Format("world_map.scale_bar", new TextArg("count", tiles)),
            new RectangleF(bar.X - LabelRoom, layout.MapStatusStrip.Y + 5f, LabelRoom - 6f, 14f),
            UiPalette.TextPrimary,
            UiPalette.TextOutline,
            UiMetrics.CaptionScale);
    }
    private CachedText ScaleText(int tiles) => _scaleTexts[BitOperations.Log2((uint)tiles)] ??= new CachedText();

    /// <summary>Names the tile under the cursor: its place, the land there and, on a made world, how wild it is.</summary>
    internal string Readout(IWorldTerrainView terrain, ExploredChunks chunks, (float X, float Y) tile, out bool explored)
    {
        int x = (int)MathF.Floor(tile.X);
        int y = (int)MathF.Floor(tile.Y);
        explored = chunks.TryGetBiome(x, y, out BiomeKind biome);
        bool isProc = terrain.ChunkWorld.Generator is ProceduralWorldGenerator;
        byte zone = isProc ? Math.Min(terrain.GetZoneTier(x, y), (byte)(s_zoneKeys.Length - 1)) : (byte)0;
        return _readout.Get(
            (x, y, (byte)biome, zone, explored, isProc, GameText.Current.Version),
            static k =>
            {
                string biomeText = k.Explored ? GameText.Get(GameText.BiomeKey((BiomeKind)k.Biome)) : GameText.Get("world_map.unexplored");
                return k.IsProc
                    ? GameText.Format(
                        "world_map.cursor_readout_zone",
                        TextArg.Ungrouped("x", k.X),
                        TextArg.Ungrouped("y", k.Y),
                        new TextArg("biome", biomeText),
                        new TextArg("zone", GameText.Get(s_zoneKeys[k.Zone])))
                    : GameText.Format("world_map.cursor_readout", TextArg.Ungrouped("x", k.X), TextArg.Ungrouped("y", k.Y), new TextArg("biome", biomeText));
            });
    }

    // The scale bar lies in the right end of the strip, clear of the land.
    private static RectangleF ScaleBarRect(in WorldMapLayout layout, float lengthPx) =>
        new(layout.MapStatusStrip.Right - EndInset - lengthPx, layout.MapStatusStrip.Y + ((layout.MapStatusStrip.Height - BarHeight) * 0.5f), lengthPx, BarHeight);
}
