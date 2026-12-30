// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>Draws the side panel: one plate with the chosen pin above and the saved pins below.</summary>
internal sealed class WorldMapSidePanelPainter
{
    private readonly CachedText _header = new();
    private readonly CachedLabel<(int X, int Y, int Version)> _coords = new();

    public static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        MapPins pins,
        WayMarker way,
        WorldMapUiState state,
        in WorldMapSidePanel panel,
        Vector2 mouse,
        bool pointerDown,
        double now)
    {
        RectangleF bounds = panel.Bounds;
        if (bounds.Height <= 0f)
        {
            return;
        }

        skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Bottom, bounds.Width, HudPlate.ShadowOffset), UiPalette.Scrim);
        skin.DrawFill(spriteBatch, in bounds, UiPalette.CardSolid);
        skin.DrawRing(spriteBatch, in bounds, 1f, UiPalette.Hairline);

        if (panel.Kind != WorldMapInspectorKind.None)
        {
            MapPinEntry? pin = panel.Kind == WorldMapInspectorKind.Pin ? pins.Find(state.SelectedPinId) : null;
            if (pin is not null)
            {
                RectangleF field = panel.NameField;
                UiTextField.Draw(spriteBatch, skin, in field, state.PinName, field.Contains(mouse));
                for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
                {
                    RectangleF icon = panel.IconButton(i);
                    UiChip.Draw(spriteBatch, skin, in icon, pin.Icon == (MapPinIconKind)i, icon.Contains(mouse));
                }
            }

            bool tracked = IsTracked(way, state, panel.Kind);
            RectangleF track = panel.TrackButton;
            UiButton.Draw(spriteBatch, skin, in track, tracked ? UiButtonKind.Secondary : UiButtonKind.Primary, UiButton.Resolve(in track, mouse, pointerDown));
            RectangleF delete = panel.DeleteButton;
            bool asked = state.IsAskingToDelete(panel.Kind == WorldMapInspectorKind.Death ? WorldMapUiState.DeathMarker : state.SelectedPinId, now);
            UiButton.Draw(spriteBatch, skin, in delete, asked ? UiButtonKind.Danger : UiButtonKind.Secondary, UiButton.Resolve(in delete, mouse, pointerDown));
            if (panel.List.Bounds.Height > 0f)
            {
                skin.DrawFill(spriteBatch, new RectangleF(bounds.X, panel.ListHead.Y, bounds.Width, 1f), UiPalette.Hairline);
            }
        }

        int deathRows = WorldMapSidePanel.DeathRows(way);
        for (int i = panel.List.Range.First; i < panel.List.Range.First + panel.List.Drawn; i++)
        {
            if (!panel.List.TryGetRect(i, out RectangleF row))
            {
                continue;
            }

            bool death = i < deathRows;
            long subject = death ? WorldMapUiState.DeathMarker : pins.All[i - deathRows].Id;
            bool chosen = death ? state.SelectedDeathMarker : !state.SelectedDeathMarker && state.SelectedPinId == subject;
            bool hover = row.Contains(mouse);
            UiRow.Draw(spriteBatch, skin, in row, hover, chosen);
            RectangleF cross = WorldMapSidePanel.RowDelete(in row);
            bool asked = state.IsAskingToDelete(subject, now);
            if (asked || cross.Contains(mouse))
            {
                UiButton.Draw(spriteBatch, skin, in cross, asked ? UiButtonKind.Danger : UiButtonKind.Secondary, UiButton.Resolve(in cross, mouse, pointerDown));
            }

            if (asked || hover)
            {
                UiPixelGlyphs.DrawIn(spriteBatch, skin, UiPixelGlyph.Cross, in cross, asked ? UiPalette.TextPrimary : UiPalette.TextMuted);
            }
        }

        RectangleF scroll = panel.ScrollTrack;
        state.PinScroll.Draw(spriteBatch, skin, in scroll, panel.List.Range, mouse);
    }

    public static void DrawGlyphs(GeometryBatch batch, MapPins pins, WayMarker way, in WorldMapSidePanel panel)
    {
        if (panel.Kind == WorldMapInspectorKind.Pin)
        {
            for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
            {
                RectangleF icon = panel.IconButton(i);
                MapPinGlyphs.DrawPin(batch, icon.Center, (MapPinIconKind)i, 6f);
            }
        }

        int deathRows = WorldMapSidePanel.DeathRows(way);
        for (int i = panel.List.Range.First; i < panel.List.Range.First + panel.List.Drawn; i++)
        {
            if (!panel.List.TryGetRect(i, out RectangleF row))
            {
                continue;
            }

            Vector2 at = new(row.X + 15f, row.Y + (row.Height * 0.5f));
            if (i < deathRows)
            {
                MapPinGlyphs.DrawDeathMarker(batch, at, 4.5f);
            }
            else
            {
                MapPinEntry pin = pins.All[i - deathRows];
                MapPinGlyphs.DrawPin(batch, at, pin.Icon, 5.2f, isActiveRoute: pin.Id == way.ActivePinId);
            }
        }
    }

    /// <summary>Draws the panel's text and returns the pin name under the cursor when its row had to cut it.</summary>
    public string? DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        MapPins pins,
        WayMarker way,
        WorldMapUiState state,
        in WorldMapSidePanel panel,
        Vector2 mouse,
        bool pointerDown,
        double now,
        out RectangleF cutRow)
    {
        cutRow = default;
        if (panel.Bounds.Height <= 0f)
        {
            return null;
        }

        if (panel.Kind != WorldMapInspectorKind.None)
        {
            this.DrawInspectorText(spriteBatch, skin, font, pins, way, state, in panel, mouse, pointerDown, now);
        }

        if (panel.List.Bounds.Height <= 0f)
        {
            return null;
        }

        string header = _header.Format(
            "world_map.pin_list_header", new TextArg("count", pins.Count), new TextArg("max", MapPinEntry.MaxPerMap));
        spriteBatch.DrawOutlinedString(
            font, header, new Vector2(panel.ListHead.X + 10f, panel.ListHead.Y + 8f), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);

        string? cut = null;
        int deathRows = WorldMapSidePanel.DeathRows(way);
        for (int i = panel.List.Range.First; i < panel.List.Range.First + panel.List.Drawn; i++)
        {
            if (!panel.List.TryGetRect(i, out RectangleF row))
            {
                continue;
            }

            bool death = i < deathRows;
            MapPinEntry? pin = death ? null : pins.All[i - deathRows];
            string text = pin is null ? GameText.Get("world_map.death_marker") : pin.Name;
            bool routed = pin is null ? way.IsTrackingDeath : pin.Id == way.ActivePinId;
            float width = row.Width - 60f;
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, text, new Vector2(row.X + 28f, row.Y + 9f), width, routed ? UiPalette.TextWarm : UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
            if (row.Contains(mouse) && font.MeasureString(text.AsSpan(), TextLayoutOptions.Default, UiMetrics.BodyScale).Width > width)
            {
                cut = text;
                cutRow = row;
            }
        }

        return cut;
    }

    private static bool IsTracked(WayMarker way, WorldMapUiState state, WorldMapInspectorKind kind) =>
        kind == WorldMapInspectorKind.Death ? way.IsTrackingDeath : way.ActivePinId == state.SelectedPinId;

    private void DrawInspectorText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        MapPins pins,
        WayMarker way,
        WorldMapUiState state,
        in WorldMapSidePanel panel,
        Vector2 mouse,
        bool pointerDown,
        double now)
    {
        bool death = panel.Kind == WorldMapInspectorKind.Death;
        (float tileX, float tileY) = death
            ? way.LastDeathTile ?? default
            : pins.Find(state.SelectedPinId) is { } pin ? (pin.TileX, pin.TileY) : default;
        string coords = _coords.Get(
            ((int)MathF.Floor(tileX), (int)MathF.Floor(tileY), GameText.Current.Version),
            static k => FormatCoords(k.X, k.Y));
        string title = GameText.Get(death ? "world_map.death_marker" : "world_map.inspector_title");
        float right = panel.Inspector.Right - 10f;
        float coordsWidth = font.MeasureString(coords, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, title, new Vector2(panel.Inspector.X + 10f, panel.Inspector.Y + 8f), right - panel.Inspector.X - 18f - coordsWidth, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        spriteBatch.DrawOutlinedString(
            font, coords, new Vector2(MathF.Floor(right - coordsWidth), panel.Inspector.Y + 10f), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        if (!death)
        {
            RectangleF field = panel.NameField;
            UiTextField.DrawText(spriteBatch, skin, font, in field, state.PinName, GameText.Get("world_map.name_placeholder"));
        }

        RectangleF track = panel.TrackButton;
        UiButton.DrawLabel(
            spriteBatch, font, GameText.Get(IsTracked(way, state, panel.Kind) ? "world_map.stop_route" : "world_map.start_route"), in track, UiButton.Resolve(in track, mouse, pointerDown));
        RectangleF delete = panel.DeleteButton;
        bool asked = state.IsAskingToDelete(death ? WorldMapUiState.DeathMarker : state.SelectedPinId, now);
        UiButton.DrawLabel(
            spriteBatch, font, GameText.Get(asked ? "world_map.delete_confirm" : "world_map.delete_pin"), in delete, UiButton.Resolve(in delete, mouse, pointerDown));
    }

    private static string FormatCoords(int x, int y)
    {
        Span<char> buffer = stackalloc char[32];
        ReadOnlySpan<char> inner = TileCoordinateText.Format(x, y, buffer);
        return string.Concat("(", inner, ")");
    }
}
