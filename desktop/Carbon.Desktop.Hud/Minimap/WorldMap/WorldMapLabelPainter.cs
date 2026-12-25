// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The names under the marks of the map.</summary>
internal sealed class WorldMapLabelPainter
{
    // Village and shrine names show from this zoom on (about 400 tiles across a 480-pixel map).
    private const float VillageLabelMinPixelsPerTile = 0.6f;

    private readonly QuestMarkText _questText = new();

    public void Draw(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        ExploredChunks chunks,
        MapPins pins,
        WayMarker way,
        WorldMapUiState state,
        in WorldMapView view,
        in WorldMapPlot plot,
        IReadOnlyList<PartyPingView> pings)
    {
        if (world.WorldBoss.View is { IsOnMap: true } boss)
        {
            float tile = MathF.Max(1f, world.ChunkWorld.TileSize);
            Under(spriteBatch, font, GameText.Get(boss.NameKey), view.Project(boss.Position.X / tile, boss.Position.Y / tile), 14f, WorldBossMarker.Color, in plot);
        }

        for (int i = 0; i < pings.Count; i++)
        {
            PartyPingView ping = pings[i];
            Under(spriteBatch, font, ping.SenderName, view.Project(ping.TileX + 0.5f, ping.TileY + 0.5f), 12f, PartyPingMarkers.ColorOf(ping.Kind), in plot);
        }

        if (world is IWorldReadModel model && model.Quests.TryGetMarker(out QuestMarker quest))
        {
            Under(spriteBatch, font, _questText.Describe(in quest), view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f), 12f, QuestGoalGlyph.Color, in plot);
        }

        if (world.Treasure.View is { IsHunting: true } hunt)
        {
            Vector2 top = view.Project(hunt.CentreX + 0.5f, hunt.CentreY + 0.5f - hunt.RadiusTiles);
            Under(spriteBatch, font, GameText.Get("treasure.map_label"), top, -18f, TreasureCircle.Color, in plot);
        }

        // Village names under their markers once zoomed in far enough to read them.
        if (state.ShowLandmarks && view.PixelsPerTile >= VillageLabelMinPixelsPerTile)
        {
            IReadOnlyList<MapLandmark> pois = chunks.Landmarks;
            for (int i = 0; i < pois.Count; i++)
            {
                MapLandmark poi = pois[i];
                Vector2 p = view.Project(poi.TileX + 0.5f, poi.TileY + 0.5f);
                if (!plot.Contains(p, 10f))
                {
                    continue;
                }

                RectangleF box = new(p.X - 70f, p.Y + 9f, 140f, 14f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(LandmarkNameKey(poi.Type)), in box, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.CaptionScale);
            }
        }

        if (!state.ShowPins)
        {
            return;
        }

        ReadOnlyCollection<MapPinEntry> all = pins.All;
        for (int i = 0; i < all.Count; i++)
        {
            MapPinEntry pin = all[i];
            if (view.PixelsPerTile < 1.2f && pin.Id != state.SelectedPinId && pin.Id != way.ActivePinId)
            {
                continue;
            }

            Vector2 p = view.Project(pin.TileX, pin.TileY);
            if (plot.Contains(p, 10f))
            {
                RectangleF box = new(p.X - 60f, p.Y + 9f, 120f, 14f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, pin.Name, in box, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
            }
        }
    }

    public static string LandmarkNameKey(PointOfInterestKind type) => LandmarkNameKey(MapLandmarkMapper.FromPointOfInterest(type));

    public static string LandmarkNameKey(MapLandmarkKind type) => type switch
    {
        MapLandmarkKind.DesertVillage => "world_map.landmark_desert_village",
        MapLandmarkKind.SnowVillage => "world_map.landmark_snow_village",
        MapLandmarkKind.SwampVillage => "world_map.landmark_swamp_village",
        MapLandmarkKind.MountainShrine => "world_map.landmark_shrine",
        MapLandmarkKind.CaveEntrance => "world_map.landmark_cave_entrance",
        MapLandmarkKind.CaveExit => "world_map.landmark_cave_exit",
        MapLandmarkKind.None or MapLandmarkKind.RiverVillage or _ => "world_map.landmark_river_village",
    };

    private static void Under(SpriteBatch spriteBatch, BitmapFont font, string label, Vector2 mark, float below, ColorRgba color, in WorldMapPlot plot)
    {
        Vector2 at = mark + new Vector2(0f, below);
        if (!plot.Contains(at, 4f))
        {
            return;
        }

        float half = font.MeasureString(label, TextLayoutOptions.Default, UiMetrics.BodyScale).Width / 2f;
        spriteBatch.DrawOutlinedString(font, label, new Vector2(at.X - half, at.Y), color, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
    }
}
