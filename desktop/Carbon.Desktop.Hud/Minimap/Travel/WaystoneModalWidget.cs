// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>The waystone window (ADR-126): the destinations with distance and bearing, and the name of the stone used.</summary>
internal sealed class WaystoneModalWidget(KnownVillages? villages = null)
{
    private const float NameWidth = 286f;

    private static readonly string[] s_bearings =
    [
        "waystone.bearing.n", "waystone.bearing.ne", "waystone.bearing.e", "waystone.bearing.se",
        "waystone.bearing.s", "waystone.bearing.sw", "waystone.bearing.w", "waystone.bearing.nw",
    ];

    private readonly CachedLabel<(WaystoneDestinationKind Kind, string Name, int Version)>[] _names =
        CachedLabel<(WaystoneDestinationKind Kind, string Name, int Version)>.Rows(WaystoneWindowLayout.Rows);

    private readonly CachedLabel<(string WorldId, BiomeKind Biome, string? Village, int Version)>[] _places =
        CachedLabel<(string WorldId, BiomeKind Biome, string? Village, int Version)>.Rows(WaystoneWindowLayout.Rows);

    private readonly CachedLabel<(int FromX, int FromY, int ToX, int ToY, bool SameWorld, bool Here, int Version)>[] _ways =
        CachedLabel<(int FromX, int FromY, int ToX, int ToY, bool SameWorld, bool Here, int Version)>.Rows(WaystoneWindowLayout.Rows);

    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        string currentWorldId,
        IWaystoneStone window,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(window);
        WaystoneView view = world.Travel.Waystones;
        bool ready = WaystoneWindowModel.IsFor(in view, window.Tile);
        RectangleF panel = WaystoneWindowLayout.Panel(viewportWidth, viewportHeight);
        int entries = ready ? view.Entries!.Length : 0;
        int pages = WaystoneWindowModel.PageCount(entries);
        int page = Math.Clamp(window.Page, 0, pages - 1);
        int here = ready ? WaystoneWindowModel.Here(in view, currentWorldId) : -1;
        RectangleF field = WaystoneWindowLayout.NameField(in panel);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        RectangleF close = WaystoneWindowLayout.Close(in panel);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, mouse, pointerDown));
        for (int row = 0; row < WaystoneWindowLayout.Rows; row++)
        {
            int entry = ready ? WaystoneWindowModel.EntryAt(in view, page, row) : -1;
            if (entry >= 0)
            {
                RectangleF rect = WaystoneWindowLayout.Row(in panel, row);

                // The stone the player stands at is the active one: it has the bar and takes no press.
                UiRow.Draw(spriteBatch, skin, in rect, hover: entry != here && mouse is { } over && rect.Contains(over), chosen: entry == here);
            }
        }

        if (pages > 1)
        {
            RectangleF pager = WaystoneWindowLayout.Pager(in panel);
            UiPager.Draw(spriteBatch, skin, in pager, page, pages, mouse, pointerDown);
        }

        if (here >= 0)
        {
            UiTextField.Draw(spriteBatch, skin, in field, window.Name, mouse is { } m && field.Contains(m));
            RectangleF rename = WaystoneWindowLayout.Rename(in panel);
            UiButton.Draw(spriteBatch, skin, in rename, UiButtonKind.Secondary, UiButton.Resolve(in rename, mouse, pointerDown));
        }

        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(geometryBatch, in panel);
        for (int row = 0; ready && row < WaystoneWindowLayout.Rows; row++)
        {
            if (WaystoneWindowModel.EntryAt(in view, page, row) is int entry and >= 0)
            {
                WaystoneDestinationView destination = view.Entries![entry];
                RectangleF rect = WaystoneWindowLayout.Row(in panel, row);
                WaystoneDestinationSigns.Draw(geometryBatch, WaystoneWindowLayout.SignCenter(in rect), destination.Kind, destination.WorldId);
            }
        }

        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("waystone.title"), panel.X + UiMetrics.WindowInset, panel.Y, panel.Width - 80f);
        if (!ready)
        {
            RectangleF waiting = WaystoneWindowLayout.Row(in panel, 3);
            UiText.DrawCenteredText(spriteBatch, font, GameText.Get("waystone.loading"), in waiting, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
        }

        for (int row = 0; ready && row < WaystoneWindowLayout.Rows; row++)
        {
            int entry = WaystoneWindowModel.EntryAt(in view, page, row);
            if (entry < 0)
            {
                continue;
            }

            this.DrawRow(spriteBatch, font, in view, currentWorldId, in panel, row, entry, entry == here, version);
        }

        if (pages > 1)
        {
            RectangleF pager = WaystoneWindowLayout.Pager(in panel);
            UiPager.DrawText(spriteBatch, font, in pager, page, pages);
        }

        if (here >= 0)
        {
            UiTextField.DrawText(spriteBatch, skin, font, in field, window.Name, GameText.Get("waystone.name_hint"));
            RectangleF rename = WaystoneWindowLayout.Rename(in panel);
            UiButton.DrawLabel(spriteBatch, font, GameText.Get("waystone.rename"), in rename, UiButton.Resolve(in rename, mouse, pointerDown));
        }

        if (view.Status != OpStatus.Ok && view.TileX == window.Tile.TileX && view.TileY == window.Tile.TileY)
        {
            RectangleF status = WaystoneWindowLayout.Status(in panel);
            string refused = GameText.Get(view.Status == OpStatus.Invalid ? "waystone.name_refused" : "waystone.refused");
            UiText.DrawCenteredText(spriteBatch, font, refused, in status, UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
        }

        spriteBatch.End();
    }

    private void DrawRow(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in WaystoneView view,
        string currentWorldId,
        in RectangleF panel,
        int row,
        int index,
        bool isHere,
        int version)
    {
        WaystoneDestinationView entry = view.Entries![index];
        RectangleF rect = WaystoneWindowLayout.Row(in panel, row);
        ColorRgba outline = UiPalette.TextOutline;
        string name = _names[row].Get((entry.Kind, entry.Name, version), static k => WaystoneDestinationNames.Of(k.Kind, k.Name));
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, name, new Vector2(rect.X + WaystoneWindowLayout.TextLeft, rect.Y + 2f), NameWidth, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        // A village of the traveller's own world, if a known one is near, says more than the land does.
        bool sameWorld = string.Equals(entry.WorldId, currentWorldId, StringComparison.OrdinalIgnoreCase);
        string? village = sameWorld ? villages?.NameNear(entry.TileX, entry.TileY) : null;
        string place = _places[row].Get((entry.WorldId, entry.Biome, village, version), static k => PlaceOf(k.WorldId, k.Biome, k.Village));
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, place, new Vector2(rect.X + WaystoneWindowLayout.TextLeft, rect.Y + 19f), NameWidth, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);

        // A distance between two worlds means nothing, so only the traveller's own world shows one.
        string way = _ways[row].Get(
            (view.TileX, view.TileY, entry.TileX, entry.TileY, sameWorld, isHere, version),
            static k => WayOf(k.FromX, k.FromY, k.ToX, k.ToY, k.SameWorld, k.Here));
        float width = MathF.Min(180f, font.MeasureString(way, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            way,
            new Vector2(MathF.Floor(rect.Right - UiMetrics.CardInset - width), rect.Y + 10f),
            180f,
            isHere ? UiPalette.TextWarm : UiPalette.TextMuted,
            outline,
            UiMetrics.CaptionScale);
    }

    internal static string PlaceOf(string worldId, BiomeKind biome, string? village) => GameText.Format(
        "waystone.place",
        new TextArg("world", GameText.Get(WorldKeyOf(worldId))),
        new TextArg("biome", village is null
            ? GameText.Get(GameText.BiomeKey(biome))
            : GameText.Format("village_place.near", new TextArg("village", village))));

    private static string WorldKeyOf(string worldId) => worldId switch
    {
        "overworld" => "party.world.overworld",
        "skyhaven" => "party.world.skyhaven",
        "caverns" => "party.world.caverns",
        _ => "party.world.elsewhere",
    };

    private static string WayOf(int fromTileX, int fromTileY, int toTileX, int toTileY, bool sameWorld, bool isHere)
    {
        if (isHere)
        {
            return GameText.Get("waystone.here");
        }

        int bearing = WaystoneRows.Bearing(fromTileX, fromTileY, toTileX, toTileY);
        return !sameWorld || bearing < 0
            ? string.Empty
            : GameText.Format(
                "waystone.way",
                new TextArg("tiles", WaystoneRows.DistanceTiles(fromTileX, fromTileY, toTileX, toTileY)),
                new TextArg("bearing", GameText.Get(s_bearings[bearing])));
    }
}
