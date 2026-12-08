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
    public static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout,
        Vector2 mouseCanvas)
    {
        skin.DrawCard(spriteBatch, in layout.InspectorCard, UiPalette.BorderSubtle);
        MapPinEntry? selectedPin = state.SelectedPinId != 0 ? archive.FindPin(state.SelectedPinId) : null;
        if (selectedPin is not null)
        {
            skin.DrawInset(spriteBatch, in layout.NameInputBox, UiPalette.SlotFill,
                state.IsEditingPinName ? UiPalette.BorderActive : UiPalette.BorderSubtle);
            for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
            {
                RectangleF ir = layout.GetInspectorIconButton(i);
                bool active = selectedPin.Icon == (MapPinIconKind)i;
                skin.DrawSlot(spriteBatch, in ir,
                    active ? UiPalette.SlotSelectedFill : UiPalette.SlotFill,
                    active ? MapPinGlyphs.GetPinColor((MapPinIconKind)i) : UiPalette.BorderSubtle);
            }

            bool isTracked = archive.ActivePinId == selectedPin.Id;
            skin.DrawButton(spriteBatch, in layout.TrackButton,
                isTracked ? UiPalette.SlotSelectedFill : UiPalette.ConfirmFill,
                isTracked ? UiPalette.BorderActive : UiPalette.ConfirmBorder);
            skin.DrawButton(spriteBatch, in layout.DeleteButton, UiPalette.DangerFill, UiPalette.DangerBorder);
        }
        else if (state.SelectedDeathMarker && archive.LastDeathTile.HasValue)
        {
            skin.DrawButton(spriteBatch, in layout.TrackButton,
                archive.IsTrackingDeath ? UiPalette.SlotSelectedFill : UiPalette.ConfirmFill,
                archive.IsTrackingDeath ? UiPalette.BorderActive : UiPalette.ConfirmBorder);
            skin.DrawButton(spriteBatch, in layout.DeleteButton, UiPalette.DangerFill, UiPalette.DangerBorder);
        }

        skin.DrawCard(spriteBatch, in layout.PinListCard, UiPalette.BorderSubtle);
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
            skin.DrawSlot(spriteBatch, in rowRect,
                isSelectedRow ? UiPalette.SlotSelectedFill : (rowRect.Contains(mouseCanvas) ? UiPalette.SlotHoverFill : UiPalette.SlotFill),
                isSelectedRow ? UiPalette.BorderActive : UiPalette.BorderSubtle);
            skin.DrawButton(spriteBatch, in delRect,
                delRect.Contains(mouseCanvas) ? UiPalette.DangerFill : UiPalette.CardFill,
                UiPalette.DangerBorder);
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
                batch.DrawLine(new Vector2(caretX, layout.NameInputBox.Y + 6f), new Vector2(caretX, layout.NameInputBox.Bottom - 6f), UiPalette.TextWarm, 1.5f);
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

    public static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        BitmapFont numericFont,
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout)
    {
        ColorRgba outline = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("world_map.inspector_title"), new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 8f), UiPalette.TextWarm, outline, 1, 0.9f);
        MapPinEntry? selectedPin = state.SelectedPinId != 0 ? archive.FindPin(state.SelectedPinId) : null;
        if (selectedPin is not null)
        {
            Span<char> coordBuf = stackalloc char[32];
            ReadOnlySpan<char> coordSpan = FormatParenCoords((int)MathF.Floor(selectedPin.TileX), (int)MathF.Floor(selectedPin.TileY), coordBuf);
            spriteBatch.DrawOutlinedString(numericFont, coordSpan, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 26f), UiPalette.TextMuted, outline, 1, 0.78f);

            bool showPlaceholder = state.IsEditingPinName && state.PinNameDraftLength == 0;
            string shownText = state.IsEditingPinName
                ? (showPlaceholder ? GameText.Get("world_map.name_placeholder") : state.PinNameDraft)
                : selectedPin.Name;
            ColorRgba nameColor = showPlaceholder ? UiPalette.TextMuted : UiPalette.TextPrimary;
            string clipped = NineSliceUiSkin.TruncateToWidth(font, shownText, layout.NameInputBox.Width - 16f, 0.85f);
            spriteBatch.DrawOutlinedString(font, clipped, new Vector2(layout.NameInputBox.X + 8f, layout.NameInputBox.Y + 7f), nameColor, outline, 1, 0.85f);

            bool isTracked = archive.ActivePinId == selectedPin.Id;
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font,
                GameText.Get(isTracked ? "world_map.stop_route" : "world_map.start_route"),
                in layout.TrackButton, UiPalette.TextPrimary, outline, 0.8f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.delete_pin"), in layout.DeleteButton, UiPalette.TextPrimary, outline, 0.8f);
        }
        else if (state.SelectedDeathMarker && archive.LastDeathTile is (float dtx, float dty))
        {
            string deathTitle = GameText.Get("world_map.death_marker");
            Span<char> deathBuf = stackalloc char[32];
            ReadOnlySpan<char> deathCoord = FormatParenCoords((int)MathF.Floor(dtx), (int)MathF.Floor(dty), deathBuf);
            spriteBatch.DrawOutlinedString(font, deathTitle, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 34f), UiPalette.TextPrimary, outline, 1, 0.85f);
            spriteBatch.DrawOutlinedString(numericFont, deathCoord, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 54f), UiPalette.TextMuted, outline, 1, 0.8f);

            NineSliceUiSkin.DrawCenteredText(spriteBatch, font,
                GameText.Get(archive.IsTrackingDeath ? "world_map.stop_route" : "world_map.start_route"),
                in layout.TrackButton, UiPalette.TextPrimary, outline, 0.8f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.delete_pin"), in layout.DeleteButton, UiPalette.TextPrimary, outline, 0.8f);
        }
        else
        {
            string emptyHint = GameText.Get("world_map.inspector_empty");
            TextLayoutOptions wrap = new(layout.InspectorCard.Width - 20f, wordWrap: true);
            spriteBatch.DrawOutlinedString(font, emptyHint, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 38f), in wrap, UiPalette.TextMuted, outline, 1, 0.78f);
        }

        string listHeader = GameText.Format(
            "world_map.pin_list_header",
            new TextArg("count", archive.Pins.Count),
            new TextArg("max", ExploredMapArchive.MaxPins));
        spriteBatch.DrawOutlinedString(font, listHeader, new Vector2(layout.PinListCard.X + 10f, layout.PinListCard.Y + 6f), UiPalette.TextWarm, outline, 1, 0.86f);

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

            string clipped = NineSliceUiSkin.TruncateToWidth(font, rowText, rowRect.Width - 62f, 0.8f);
            spriteBatch.DrawOutlinedString(font, clipped, new Vector2(rowRect.X + 28f, rowRect.Y + 9f), rowColor, outline, 1, 0.8f);
        }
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
