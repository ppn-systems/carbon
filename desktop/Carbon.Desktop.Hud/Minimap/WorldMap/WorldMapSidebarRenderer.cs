// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// Renders Pass 1/2/3 of the World Map sidebar (Inspector card and scrollable Pin List).
/// </summary>
internal static class WorldMapSidebarRenderer
{
    private static readonly CachedText s_pinListHeader = new();
    public static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout,
        Vector2 mouseCanvas,
        bool pointerDown = false)
    {
        UiSurface.DrawCard(spriteBatch, skin, in layout.InspectorCard);
        MapPinEntry? selectedPin = state.SelectedPinId != 0 ? archive.FindPin(state.SelectedPinId) : null;
        UiButtonState track = UiButton.Resolve(in layout.TrackButton, mouseCanvas, pointerDown);
        UiButtonState delete = UiButton.Resolve(in layout.DeleteButton, mouseCanvas, pointerDown);
        if (selectedPin is not null)
        {
            skin.DrawFill(spriteBatch, in layout.NameInputBox, UiPalette.GlassCell);
            skin.DrawOutline(spriteBatch, in layout.NameInputBox, state.IsEditingPinName ? UiPalette.Ember : UiPalette.SlotOutline);
            for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
            {
                RectangleF ir = layout.GetInspectorIconButton(i);
                bool active = selectedPin.Icon == (MapPinIconKind)i;
                UiSurface.DrawSlot(spriteBatch, skin, in ir, empty: false, hover: ir.Contains(mouseCanvas), accent: active ? UiPalette.Ember : default);
            }

            bool isTracked = archive.ActivePinId == selectedPin.Id;
            UiButton.Draw(spriteBatch, skin, in layout.TrackButton, isTracked ? UiButtonKind.Secondary : UiButtonKind.Primary, track);
            UiButton.Draw(spriteBatch, skin, in layout.DeleteButton, UiButtonKind.Danger, delete);
        }
        else if (state.SelectedDeathMarker && archive.LastDeathTile.HasValue)
        {
            UiButton.Draw(spriteBatch, skin, in layout.TrackButton, archive.IsTrackingDeath ? UiButtonKind.Secondary : UiButtonKind.Primary, track);
            UiButton.Draw(spriteBatch, skin, in layout.DeleteButton, UiButtonKind.Danger, delete);
        }

        UiSurface.DrawCard(spriteBatch, skin, in layout.PinListCard);
        (int start, int visCount, int deathOffset) = GetVisiblePinWindow(archive, state, in layout);
        for (int vis = 0; vis < visCount; vis++)
        {
            int itemIdx = start + vis;
            RectangleF rowRect = layout.GetPinRowRect(vis);
            RectangleF delRect = layout.GetPinRowDeleteRect(vis);
            bool isDeath = deathOffset == 1 && itemIdx == 0;
            bool isSelectedRow = isDeath
                ? state.SelectedDeathMarker
                : (!state.SelectedDeathMarker && selectedPin is not null && archive.Pins[itemIdx - deathOffset].Id == selectedPin.Id);
            UiSurface.DrawSlot(spriteBatch, skin, in rowRect, empty: false, hover: rowRect.Contains(mouseCanvas), accent: isSelectedRow ? UiPalette.Ember : default);
            UiButton.Draw(spriteBatch, skin, in delRect, UiButtonKind.Danger, UiButton.Resolve(in delRect, mouseCanvas, pointerDown));
        }
    }

    public static void DrawGeometry(
        GeometryBatch batch,
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout,
        float animTime)
    {
        MapPinEntry? selectedPin = state.SelectedPinId != 0 ? archive.FindPin(state.SelectedPinId) : null;
        if (selectedPin is not null)
        {
            for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
            {
                MapPinGlyphs.DrawPin(batch, layout.GetInspectorIconButton(i).Center, (MapPinIconKind)i, 6f);
            }

            if (state.IsEditingPinName && ((int)(animTime * 2f) & 1) == 0)
            {
                float caretX = layout.NameInputBox.X + 8f + (state.PinNameDraftLength * 7.2f);
                caretX = MathF.Min(caretX, layout.NameInputBox.Right - 8f);
                batch.DrawLine(new Vector2(caretX, layout.NameInputBox.Y + 6f), new Vector2(caretX, layout.NameInputBox.Bottom - 6f), UiPalette.Ember, 1.5f);
            }
        }

        (int start, int visCount, int deathOffset) = GetVisiblePinWindow(archive, state, in layout);
        for (int vis = 0; vis < visCount; vis++)
        {
            int itemIdx = start + vis;
            RectangleF rowRect = layout.GetPinRowRect(vis);
            RectangleF delRect = layout.GetPinRowDeleteRect(vis);
            Vector2 iconPos = new(rowRect.X + 15f, rowRect.Y + (rowRect.Height * 0.5f));
            if (deathOffset == 1 && itemIdx == 0)
            {
                MapPinGlyphs.DrawDeathMarker(batch, iconPos, 4.5f);
            }
            else
            {
                MapPinEntry pin = archive.Pins[itemIdx - deathOffset];
                MapPinGlyphs.DrawPin(batch, iconPos, pin.Icon, 5.2f, isActiveRoute: pin.Id == archive.ActivePinId);
            }

            WorldMapModalWidget.DrawCloseCross(batch, in delRect, 4.2f);
        }
    }

    /// <summary>Draws the sidebar's text and returns the pin name under the cursor when its row had to cut it.</summary>
    public static string? DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        BitmapFont numericFont,
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout,
        Vector2 mouseCanvas,
        out RectangleF cutRow)
    {
        ColorRgba outline = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("world_map.inspector_title"), new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 8f), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);
        MapPinEntry? selectedPin = state.SelectedPinId != 0 ? archive.FindPin(state.SelectedPinId) : null;
        if (selectedPin is not null)
        {
            Span<char> coordBuf = stackalloc char[32];
            ReadOnlySpan<char> coordSpan = FormatParenCoords((int)MathF.Floor(selectedPin.TileX), (int)MathF.Floor(selectedPin.TileY), coordBuf);
            spriteBatch.DrawOutlinedString(numericFont, coordSpan, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 26f), UiPalette.TextMuted, outline, 1, UiMetrics.CaptionScale);

            bool showPlaceholder = state.IsEditingPinName && state.PinNameDraftLength == 0;
            string shownText = state.IsEditingPinName
                ? (showPlaceholder ? GameText.Get("world_map.name_placeholder") : state.PinNameDraft)
                : selectedPin.Name;
            ColorRgba nameColor = showPlaceholder ? UiPalette.TextMuted : UiPalette.TextPrimary;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, shownText, new Vector2(layout.NameInputBox.X + 8f, layout.NameInputBox.Y + 7f), layout.NameInputBox.Width - 16f, nameColor, outline, UiMetrics.BodyScale);

            bool isTracked = archive.ActivePinId == selectedPin.Id;
            DrawButtonLabels(spriteBatch, font, isTracked, in layout, mouseCanvas);
        }
        else if (state.SelectedDeathMarker && archive.LastDeathTile is (float dtx, float dty))
        {
            string deathTitle = GameText.Get("world_map.death_marker");
            Span<char> deathBuf = stackalloc char[32];
            ReadOnlySpan<char> deathCoord = FormatParenCoords((int)MathF.Floor(dtx), (int)MathF.Floor(dty), deathBuf);
            spriteBatch.DrawOutlinedString(font, deathTitle, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 34f), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);
            spriteBatch.DrawOutlinedString(numericFont, deathCoord, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 54f), UiPalette.TextMuted, outline, 1, UiMetrics.BodyScale);

            DrawButtonLabels(spriteBatch, font, archive.IsTrackingDeath, in layout, mouseCanvas);
        }
        else
        {
            string emptyHint = GameText.Get("world_map.inspector_empty");
            TextLayoutOptions wrap = new(layout.InspectorCard.Width - 20f, wordWrap: true);
            spriteBatch.DrawOutlinedString(font, emptyHint, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 38f), in wrap, UiPalette.TextMuted, outline, 1, UiMetrics.CaptionScale);
        }

        string listHeader = s_pinListHeader.Format(
            "world_map.pin_list_header",
            new TextArg("count", archive.Pins.Count),
            new TextArg("max", ExploredMapArchive.MaxPins));
        spriteBatch.DrawOutlinedString(font, listHeader, new Vector2(layout.PinListCard.X + 10f, layout.PinListCard.Y + 6f), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);

        string? cutName = null;
        cutRow = default;
        (int start, int visCount, int deathOffset) = GetVisiblePinWindow(archive, state, in layout);
        for (int vis = 0; vis < visCount; vis++)
        {
            int itemIdx = start + vis;
            RectangleF rowRect = layout.GetPinRowRect(vis);
            string rowText;
            ColorRgba rowColor = UiPalette.TextPrimary;
            if (deathOffset == 1 && itemIdx == 0)
            {
                rowText = GameText.Get("world_map.death_marker");
                if (archive.IsTrackingDeath)
                {
                    rowColor = UiPalette.TextWarm;
                }
            }
            else
            {
                MapPinEntry pin = archive.Pins[itemIdx - deathOffset];
                rowText = pin.Name;
                if (pin.Id == archive.ActivePinId)
                {
                    rowColor = UiPalette.TextWarm;
                }
            }

            float nameWidth = rowRect.Width - 62f;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, rowText, new Vector2(rowRect.X + 28f, rowRect.Y + 9f), nameWidth, rowColor, outline, UiMetrics.BodyScale);
            if (rowRect.Contains(mouseCanvas) && font.MeasureString(rowText.AsSpan(), TextLayoutOptions.Default, UiMetrics.BodyScale).Width > nameWidth)
            {
                cutName = rowText;
                cutRow = rowRect;
            }
        }

        return cutName;
    }

    private static void DrawButtonLabels(SpriteBatch spriteBatch, BitmapFont font, bool tracked, in WorldMapLayout layout, Vector2 mouseCanvas)
    {
        UiButton.DrawLabel(
            spriteBatch,
            font,
            GameText.Get(tracked ? "world_map.stop_route" : "world_map.start_route"),
            in layout.TrackButton,
            UiButton.Resolve(in layout.TrackButton, mouseCanvas, pointerDown: false));
        UiButton.DrawLabel(
            spriteBatch,
            font,
            GameText.Get("world_map.delete_pin"),
            in layout.DeleteButton,
            UiButton.Resolve(in layout.DeleteButton, mouseCanvas, pointerDown: false));
    }

    public static (int Start, int VisibleCount, int DeathOffset) GetVisiblePinWindow(
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout)
    {
        int deathOffset = archive.LastDeathTile.HasValue ? 1 : 0;
        int totalRows = archive.Pins.Count + deathOffset;
        int maxOffset = Math.Max(0, totalRows - layout.VisiblePinRows);
        int start = Math.Clamp(state.PinListScrollOffset, 0, maxOffset);
        state.PinListScrollOffset = start;
        int visCount = Math.Min(layout.VisiblePinRows, Math.Max(0, totalRows - start));
        return (start, visCount, deathOffset);
    }

    private static ReadOnlySpan<char> FormatParenCoords(int tileX, int tileY, Span<char> buffer)
    {
        if (buffer.Length < 8)
        {
            return [];
        }

        buffer[0] = '(';
        ReadOnlySpan<char> inner = MinimapRadarWidget.FormatCoordinates(tileX, tileY, buffer[1..]);
        if (inner.IsEmpty || 1 + inner.Length >= buffer.Length)
        {
            return [];
        }

        buffer[1 + inner.Length] = ')';
        return buffer[..(2 + inner.Length)];
    }
}
