// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The card that says what the map's marks mean.</summary>
internal static class WorldMapLegend
{
    private static readonly string[] s_keys =
    [
        "world_map.legend_village",
        "world_map.legend_shrine",
        "world_map.legend_cave_entrance",
        "world_map.legend_cave_exit",
        "world_map.legend_trader",
        "world_map.legend_smith",
        "world_map.legend_player",
        "world_map.legend_monster",
        "world_map.legend_elite",
        "world_map.legend_boss",
        "world_map.death_marker",
        "world_map.legend_airship",
    ];

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapLayout layout)
    {
        skin.DrawFill(spriteBatch, in layout.LegendCard, UiPalette.CardSolid);
        skin.DrawRing(spriteBatch, in layout.LegendCard, 1f, UiPalette.Hairline);
    }

    public static void DrawGlyphs(GeometryBatch batch, in WorldMapLayout layout)
    {
        MapPinGlyphs.DrawVillageMarker(batch, layout.GetLegendGlyphCenter(0), 5.5f, MapLandmarkKind.RiverVillage);
        MapPinGlyphs.DrawShrineMarker(batch, layout.GetLegendGlyphCenter(1), 4.6f);
        MapPinGlyphs.DrawCaveEntranceMarker(batch, layout.GetLegendGlyphCenter(2), 4.8f);
        MapPinGlyphs.DrawCaveExitMarker(batch, layout.GetLegendGlyphCenter(3), 4.8f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.Trader, layout.GetLegendGlyphCenter(4), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.Blacksmith, layout.GetLegendGlyphCenter(5), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.Player, layout.GetLegendGlyphCenter(6), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.Monster, layout.GetLegendGlyphCenter(7), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.MonsterElite, layout.GetLegendGlyphCenter(8), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.MonsterBoss, layout.GetLegendGlyphCenter(9), 1.0f);
        MapPinGlyphs.DrawDeathMarker(batch, layout.GetLegendGlyphCenter(10), 4.5f);
        MapPinGlyphs.DrawAirshipMarker(batch, layout.GetLegendGlyphCenter(11), 4.6f);
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in WorldMapLayout layout)
    {
        for (int row = 0; row < WorldMapLayout.LegendRowCount; row++)
        {
            Vector2 glyph = layout.GetLegendGlyphCenter(row);
            spriteBatch.DrawOutlinedString(font, GameText.Get(s_keys[row]), new Vector2(glyph.X + 14f, glyph.Y - 7f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
        }
    }
}
