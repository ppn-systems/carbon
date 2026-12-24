// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Travel;

/// <summary>The waystone window (ADR-126): the destinations with distance and bearing, and the name of the stone used.</summary>
internal sealed class WaystoneModalWidget
{
    private static readonly string[] s_bearings =
    [
        "waystone.bearing.n", "waystone.bearing.ne", "waystone.bearing.e", "waystone.bearing.se",
        "waystone.bearing.s", "waystone.bearing.sw", "waystone.bearing.w", "waystone.bearing.nw",
    ];

    private readonly CachedLabel<(WaystoneDestinationKind Kind, string Name, int Version)>[] _names =
        CachedLabel<(WaystoneDestinationKind Kind, string Name, int Version)>.Rows(WaystoneWindowLayout.Rows);

    private readonly CachedLabel<(string WorldId, BiomeKind Biome, int Version)>[] _places =
        CachedLabel<(string WorldId, BiomeKind Biome, int Version)>.Rows(WaystoneWindowLayout.Rows);

    private readonly CachedLabel<(int FromX, int FromY, int ToX, int ToY, bool SameWorld, bool Here, int Version)>[] _ways =
        CachedLabel<(int FromX, int FromY, int ToX, int ToY, bool SameWorld, bool Here, int Version)>.Rows(WaystoneWindowLayout.Rows);

    private readonly CachedLabel<(int Page, int Pages, int Version)> _page = new();

    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        string currentWorldId,
        HudUiState state,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(state);
        WaystoneView view = world.Waystones;
        bool ready = WaystoneWindowModel.IsFor(in view, state.WaystoneTile);
        RectangleF panel = WaystoneWindowLayout.Panel(viewportWidth, viewportHeight);
        int entries = ready ? view.Entries!.Length : 0;
        int pages = WaystoneWindowModel.PageCount(entries);
        int page = Math.Clamp(state.WaystonePage, 0, pages - 1);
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
                UiButton.Draw(spriteBatch, skin, in rect, UiButtonKind.Primary, UiButton.Resolve(in rect, mouse, pointerDown, entry != here));
            }
        }

        if (pages > 1)
        {
            RectangleF previous = WaystoneWindowLayout.Previous(in panel);
            UiButton.Draw(spriteBatch, skin, in previous, UiButtonKind.Primary, UiButton.Resolve(in previous, mouse, pointerDown, page > 0));
            RectangleF next = WaystoneWindowLayout.Next(in panel);
            UiButton.Draw(spriteBatch, skin, in next, UiButtonKind.Primary, UiButton.Resolve(in next, mouse, pointerDown, page < pages - 1));
        }

        if (here >= 0)
        {
            state.WaystoneName.DrawSkin(spriteBatch, skin, in field, mouse is { } m && field.Contains(m));
            RectangleF rename = WaystoneWindowLayout.Rename(in panel);
            UiButton.Draw(spriteBatch, skin, in rename, UiButtonKind.Primary, UiButton.Resolve(in rename, mouse, pointerDown));
        }

        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(geometryBatch, in panel);
        if (here >= 0)
        {
            state.WaystoneName.DrawCaret(geometryBatch, font, in field);
        }

        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("waystone.title"), panel.X + 16f, panel.Y, panel.Width - 80f);
        if (!ready)
        {
            RectangleF waiting = WaystoneWindowLayout.Row(in panel, 3);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("waystone.loading"), in waiting, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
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
            string label = _page.Get(
                (page, pages, version),
                static k => GameText.Format("waystone.page", new TextArg("page", k.Page + 1), new TextArg("pages", k.Pages)));
            RectangleF text = WaystoneWindowLayout.PageText(in panel);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in text, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
            RectangleF previous = WaystoneWindowLayout.Previous(in panel);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "<", in previous, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
            RectangleF next = WaystoneWindowLayout.Next(in panel);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, ">", in next, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        }

        if (here >= 0)
        {
            state.WaystoneName.DrawText(spriteBatch, font, in field, GameText.Get("waystone.name_hint"));
            RectangleF rename = WaystoneWindowLayout.Rename(in panel);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("waystone.rename"), in rename, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        }

        if (view.Status != OpStatus.Ok && view.TileX == state.WaystoneTile.TileX && view.TileY == state.WaystoneTile.TileY)
        {
            RectangleF status = WaystoneWindowLayout.Status(in panel);
            string refused = GameText.Get(view.Status == OpStatus.Invalid ? "waystone.name_refused" : "waystone.refused");
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, refused, in status, UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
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
        string name = _names[row].Get((entry.Kind, entry.Name, version), static k => NameOf(k.Kind, k.Name));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch, font, name, new Vector2(rect.X + 10f, rect.Y + 2f), 260f, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        string place = _places[row].Get(
            (entry.WorldId, entry.Biome, version),
            static k => GameText.Format(
                "waystone.place",
                new TextArg("world", GameText.Get(WorldKeyOf(k.WorldId))),
                new TextArg("biome", GameText.Get(GameText.BiomeKey(k.Biome)))));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch, font, place, new Vector2(rect.X + 10f, rect.Y + 18f), 300f, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);

        // A distance between two worlds means nothing, so only the traveller's own world shows one.
        bool sameWorld = string.Equals(entry.WorldId, currentWorldId, StringComparison.OrdinalIgnoreCase);
        string way = _ways[row].Get(
            (view.TileX, view.TileY, entry.TileX, entry.TileY, sameWorld, isHere, version),
            static k => WayOf(k.FromX, k.FromY, k.ToX, k.ToY, k.SameWorld, k.Here));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch, font, way, new Vector2(rect.X + 340f, rect.Y + 10f), 170f, UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
    }

    private static string NameOf(WaystoneDestinationKind kind, string name) => kind switch
    {
        WaystoneDestinationKind.HomeBed => GameText.Get("waystone.home"),
        WaystoneDestinationKind.Skyhaven => GameText.Get("waystone.skyhaven"),
        WaystoneDestinationKind.Waystone => name.Length > 0 ? name : GameText.Get("waystone.unnamed"),
        _ => name,
    };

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
