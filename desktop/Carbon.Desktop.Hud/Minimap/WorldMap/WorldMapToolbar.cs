// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The row of tools over the map: chips for what stays chosen, buttons for what happens once.</summary>
internal static class WorldMapToolbar
{
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapLayout layout, WorldMapUiState state, Vector2 mouse, bool pointerDown)
    {
        Chip(spriteBatch, skin, in layout.BrowseModeButton, state.ArmedPinIcon is null, mouse);
        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
        {
            RectangleF tool = layout.GetPinToolButton(i);
            Chip(spriteBatch, skin, in tool, state.ArmedPinIcon == (MapPinIconKind)i, mouse);
        }

        Chip(spriteBatch, skin, in layout.FilterMonstersButton, state.ShowMonsters, mouse);
        Chip(spriteBatch, skin, in layout.FilterLandmarksButton, state.ShowLandmarks, mouse);
        Chip(spriteBatch, skin, in layout.FilterPinsButton, state.ShowPins, mouse);
        Button(spriteBatch, skin, in layout.CenterButton, mouse, pointerDown);
        Button(spriteBatch, skin, in layout.ZoomOutButton, mouse, pointerDown);
        Button(spriteBatch, skin, in layout.ZoomInButton, mouse, pointerDown);
        DrawZoomSign(spriteBatch, skin, UiPixelGlyph.Minus, in layout.ZoomOutButton, mouse, pointerDown);
        DrawZoomSign(spriteBatch, skin, UiPixelGlyph.Plus, in layout.ZoomInButton, mouse, pointerDown);
    }

    public static void DrawGlyphs(GeometryBatch batch, in WorldMapLayout layout)
    {
        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
        {
            RectangleF tool = layout.GetPinToolButton(i);
            MapPinGlyphs.DrawPin(batch, tool.Center, (MapPinIconKind)i, 6.5f);
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in WorldMapLayout layout, WorldMapUiState state, Vector2 mouse, bool pointerDown)
    {
        UiChip.DrawText(spriteBatch, font, GameText.Get("world_map.tool_browse"), in layout.BrowseModeButton, state.ArmedPinIcon is null);
        UiChip.DrawText(spriteBatch, font, GameText.Get("world_map.filter_monsters"), in layout.FilterMonstersButton, state.ShowMonsters);
        UiChip.DrawText(spriteBatch, font, GameText.Get("world_map.filter_landmarks"), in layout.FilterLandmarksButton, state.ShowLandmarks);
        UiChip.DrawText(spriteBatch, font, GameText.Get("world_map.filter_pins"), in layout.FilterPinsButton, state.ShowPins);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("world_map.center"), in layout.CenterButton, UiButton.Resolve(in layout.CenterButton, mouse, pointerDown));
    }

    private static void Chip(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF rect, bool on, Vector2 mouse) =>
        UiChip.Draw(spriteBatch, skin, in rect, on, rect.Contains(mouse));

    private static void Button(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF rect, Vector2 mouse, bool pointerDown) =>
        UiButton.Draw(spriteBatch, skin, in rect, UiButtonKind.Secondary, UiButton.Resolve(in rect, mouse, pointerDown));

    private static void DrawZoomSign(SpriteBatch spriteBatch, NineSliceUiSkin skin, UiPixelGlyph glyph, in RectangleF rect, Vector2 mouse, bool pointerDown)
    {
        UiButtonState state = UiButton.Resolve(in rect, mouse, pointerDown);
        RectangleF at = UiButton.LabelRect(in rect, state);
        UiPixelGlyphs.DrawIn(spriteBatch, skin, glyph, in at, UiButton.TextColor(state));
    }
}
