// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The card that says what the map's marks mean.</summary>
internal static class WorldMapLegend
{
    private const float LegendHeroSize = 12f;

    private static readonly string[] s_keys =
    [
        "world_map.legend_hero",
        "world_map.legend_quest",
        "world_map.legend_village",
        "world_map.legend_shrine",
        "world_map.legend_cave_entrance",
        "world_map.legend_cave_exit",
        "world_map.legend_trader",
        "world_map.legend_smith",
        "world_map.legend_player",
        "world_map.legend_party",
        "world_map.legend_monster",
        "world_map.legend_elite",
        "world_map.legend_boss",
        "world_map.death_marker",
        "world_map.legend_airship",
        "world_map.legend_waystone",
        "world_map.legend_home",
        "world_map.legend_outpost_held",
        "world_map.legend_outpost_freed",
        "world_map.legend_inn",
        "world_map.legend_lighthouse",
        "world_map.legend_hotspring",
        "world_map.legend_shipwreck",
        "world_map.legend_sunken_temple",
    ];

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapLayout layout)
    {
        skin.DrawFill(spriteBatch, in layout.LegendCard, UiPalette.CardSolid);
        skin.DrawRing(spriteBatch, in layout.LegendCard, 1f, UiPalette.Hairline);
    }

    public static void DrawGlyphs(GeometryBatch batch, in WorldMapLayout layout)
    {
        HeroMark.Draw(batch, layout.GetLegendGlyphCenter(0), new Vector2(0f, -1f), LegendHeroSize);
        QuestGoalGlyph.Draw(batch, layout.GetLegendGlyphCenter(1), 6f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(2), MapLandmarkKind.RiverVillage, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(3), MapLandmarkKind.MountainShrine, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(4), MapLandmarkKind.CaveEntrance, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(5), MapLandmarkKind.CaveExit, 1f);
        ActorGlyphs.DrawActorMarker(batch, MinimapIconKind.Trader, layout.GetLegendGlyphCenter(6), 1.32f);
        ActorGlyphs.DrawActorMarker(batch, MinimapIconKind.Blacksmith, layout.GetLegendGlyphCenter(7), 1.32f);
        ActorGlyphs.DrawActorMarker(batch, MinimapIconKind.Player, layout.GetLegendGlyphCenter(8), 1.32f);
        PartyMapMarkers.Draw(batch, layout.GetLegendGlyphCenter(9), 1f);
        ActorGlyphs.DrawActorMarker(batch, MinimapIconKind.Monster, layout.GetLegendGlyphCenter(10), 1.32f);
        ActorGlyphs.DrawActorMarker(batch, MinimapIconKind.MonsterElite, layout.GetLegendGlyphCenter(11), 1.32f);
        ActorGlyphs.DrawActorMarker(batch, MinimapIconKind.MonsterBoss, layout.GetLegendGlyphCenter(12), 1.0f);
        MapPinGlyphs.DrawDeathMarker(batch, layout.GetLegendGlyphCenter(13), 4.5f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(14), MapLandmarkKind.Balloon, 1f);
        LandmarkGlyphs.DrawWaystone(batch, layout.GetLegendGlyphCenter(15), 1f);
        LandmarkGlyphs.DrawHomeBed(batch, layout.GetLegendGlyphCenter(16), 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(17), MapLandmarkKind.OutpostHeld, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(18), MapLandmarkKind.OutpostFreed, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(19), MapLandmarkKind.Inn, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(20), MapLandmarkKind.Lighthouse, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(21), MapLandmarkKind.HotSpring, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(22), MapLandmarkKind.Shipwreck, 1f);
        LandmarkGlyphs.Draw(batch, layout.GetLegendGlyphCenter(23), MapLandmarkKind.SunkenTemple, 1f);
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in WorldMapLayout layout)
    {
        for (int row = 0; row < WorldMapLayout.LegendRowCount; row++)
        {
            Vector2 glyph = layout.GetLegendGlyphCenter(row);
            spriteBatch.DrawOutlinedString(font, GameText.Get(s_keys[row]), new Vector2(glyph.X + 14f, glyph.Y - 7f), UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }
}
