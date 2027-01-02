// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Minimap.Markers;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Hud.Minimap.WorldMap.Marks;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Minimap.WorldMap;

/// <summary>The card that says what the map's marks mean.</summary>
internal static class WorldMapLegend
{
    private const float LegendHeroSize = 12f;

    // Top to bottom, then the second column: the one list of what the card explains, and in what order.
    private static readonly Row[] s_rows =
    [
        new("world_map.legend_hero", MapMarkKind.Hero),
        new("world_map.legend_quest", MapMarkKind.Quest),
        Place("world_map.legend_village", MapLandmarkKind.RiverVillage),
        Place("world_map.legend_shrine", MapLandmarkKind.MountainShrine),
        Place("world_map.legend_cave_entrance", MapLandmarkKind.CaveEntrance),
        Place("world_map.legend_cave_exit", MapLandmarkKind.CaveExit),
        Place("world_map.legend_deep_shaft", MapLandmarkKind.DeepShaft),
        Place("world_map.legend_deep_ascent", MapLandmarkKind.DeepAscent),
        Place("world_map.legend_left_home", MapLandmarkKind.LeftHome),
        Place("world_map.legend_miners_camp", MapLandmarkKind.MinersCamp),
        Place("world_map.legend_root_temple", MapLandmarkKind.RootTemple),
        Place("world_map.legend_great_temple", MapLandmarkKind.GreatTemple),
        Figure("world_map.legend_trader", MinimapIconKind.Trader),
        Figure("world_map.legend_smith", MinimapIconKind.Blacksmith),
        Figure("world_map.legend_player", MinimapIconKind.Player),
        new("world_map.legend_party", MapMarkKind.Party),
        Figure("world_map.legend_monster", MinimapIconKind.Monster),
        Figure("world_map.legend_elite", MinimapIconKind.MonsterElite),
        Figure("world_map.legend_boss", MinimapIconKind.MonsterBoss),
        new("world_map.death_marker", MapMarkKind.Death),
        Place("world_map.legend_airship", MapLandmarkKind.Balloon),
        new("world_map.legend_waystone", MapMarkKind.Waystone),
        new("world_map.legend_home", MapMarkKind.HomeBed),
        Place("world_map.legend_outpost_held", MapLandmarkKind.OutpostHeld),
        Place("world_map.legend_outpost_freed", MapLandmarkKind.OutpostFreed),
        Place("world_map.legend_inn", MapLandmarkKind.Inn),
        Place("world_map.legend_lighthouse", MapLandmarkKind.Lighthouse),
        Place("world_map.legend_hotspring", MapLandmarkKind.HotSpring),
        Place("world_map.legend_shipwreck", MapLandmarkKind.Shipwreck),
        Place("world_map.legend_sunken_temple", MapLandmarkKind.SunkenTemple),
        Place("world_map.legend_keeper_lair", MapLandmarkKind.KeeperLair),
    ];

    /// <summary>Gets how many rows the card has.</summary>
    public static int RowCount => s_rows.Length;

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapLayout layout)
    {
        skin.DrawFill(spriteBatch, in layout.LegendCard, UiPalette.CardSolid);
        skin.DrawRing(spriteBatch, in layout.LegendCard, 1f, UiPalette.Hairline);
    }

    public static void DrawGlyphs(GeometryBatch batch, in WorldMapLayout layout)
    {
        for (int row = 0; row < s_rows.Length; row++)
        {
            DrawGlyph(batch, s_rows[row], layout.GetLegendGlyphCenter(row));
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in WorldMapLayout layout)
    {
        for (int row = 0; row < s_rows.Length; row++)
        {
            Vector2 glyph = layout.GetLegendGlyphCenter(row);
            spriteBatch.DrawOutlinedString(font, GameText.Get(s_rows[row].Key), new Vector2(glyph.X + 14f, glyph.Y - 7f), UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    // As the map draws the same mark, at the card's smaller size.
    private static void DrawGlyph(GeometryBatch batch, Row row, Vector2 at)
    {
        if (row.Mark == MapMarkKind.Hero)
        {
            HeroMark.Draw(batch, at, new Vector2(0f, -1f), LegendHeroSize);
        }
        else if (row.Mark == MapMarkKind.Quest)
        {
            QuestGoalGlyph.Draw(batch, at, 6f);
        }
        else if (row.Mark == MapMarkKind.Actor)
        {
            MinimapIconKind figure = (MinimapIconKind)row.Variant;
            ActorGlyphs.DrawActorMarker(batch, figure, at, figure == MinimapIconKind.MonsterBoss ? 1f : 1.32f);
        }
        else if (row.Mark == MapMarkKind.Party)
        {
            PartyMapMarkers.Draw(batch, at, 1f);
        }
        else if (row.Mark == MapMarkKind.Death)
        {
            MapPinGlyphs.DrawDeathMarker(batch, at, 4.5f);
        }
        else if (row.Mark == MapMarkKind.Waystone)
        {
            LandmarkGlyphs.DrawWaystone(batch, at, 1f);
        }
        else if (row.Mark == MapMarkKind.HomeBed)
        {
            LandmarkGlyphs.DrawHomeBed(batch, at, 1f);
        }
        else
        {
            LandmarkGlyphs.Draw(batch, at, (MapLandmarkKind)row.Variant, 1f);
        }
    }

    private static Row Place(string key, MapLandmarkKind place) => new(key, MapSign.Of(place).Mark, (byte)place);

    private static Row Figure(string key, MinimapIconKind figure) => new(key, MapMarkKind.Actor, (byte)figure);

    private readonly record struct Row(string Key, MapMarkKind Mark, byte Variant = 0);
}
