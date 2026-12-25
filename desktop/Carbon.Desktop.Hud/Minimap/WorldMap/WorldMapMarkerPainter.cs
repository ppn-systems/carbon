// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>Everything that stands on the map: places, creatures, party, goals, pins and the player.</summary>
internal sealed class WorldMapMarkerPainter
{
    private readonly BalloonLocator _balloon = new();

    public void Draw(
        GeometryBatch batch,
        IWorldReadModel world,
        ExploredChunks chunks,
        MapPins pins,
        WayMarker way,
        WorldMapUiState state,
        in WorldMapView view,
        in WorldMapPlot plot,
        IReadOnlyList<PartyPingView> pings,
        PartyView? party)
    {
        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
        // Permanent discovered POIs
        if (state.ShowLandmarks)
        {
            IReadOnlyList<MapLandmark> pois = chunks.Landmarks;
            for (int i = 0; i < pois.Count; i++)
            {
                MapLandmark poi = pois[i];
                Vector2 p = view.Project(poi.TileX + 0.5f, poi.TileY + 0.5f);
                if (!plot.Contains(p, 8f))
                {
                    continue;
                }

                if (poi.Type == MapLandmarkKind.MountainShrine)
                {
                    MapPinGlyphs.DrawShrineMarker(batch, p, 6f);
                }
                else if (poi.Type == MapLandmarkKind.CaveEntrance)
                {
                    MapPinGlyphs.DrawCaveEntranceMarker(batch, p, 6.2f);
                }
                else if (poi.Type == MapLandmarkKind.CaveExit)
                {
                    MapPinGlyphs.DrawCaveExitMarker(batch, p, 6.2f);
                }
                else
                {
                    MapPinGlyphs.DrawVillageMarker(batch, p, 7f, poi.Type);
                }
            }
        }

        if (state.ShowLandmarks && _balloon.Find(world.ChunkWorld) is (int balloonX, int balloonY))
        {
            Vector2 at = view.Project(balloonX + 0.5f, balloonY + 0.5f);
            if (plot.Contains(at, 10f))
            {
                MapPinGlyphs.DrawAirshipMarker(batch, at, 7f);
            }
        }

        // Live AoI entities
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is Contracts.Entities.EntityKind.LootDrop or Contracts.Entities.EntityKind.Projectile or Contracts.Entities.EntityKind.Pet)
            {
                continue;
            }

            MinimapIconKind kind = MinimapIconCollector.Classify(in r, world);
            bool isLandmarkNpc = kind is MinimapIconKind.Trader or MinimapIconKind.Blacksmith or MinimapIconKind.Npc;
            if (isLandmarkNpc && !state.ShowLandmarks)
            {
                continue;
            }

            if (!isLandmarkNpc && !state.ShowMonsters)
            {
                continue;
            }

            Vector2 p = view.ProjectWorld(r.Position, tileSize);
            if (!plot.Contains(p, 6f))
            {
                continue;
            }

            MapPinGlyphs.DrawActorMarker(batch, kind, p, scale: 1.32f);
        }

        if (world.WorldBoss.View is { IsOnMap: true } boss)
        {
            Vector2 spot = view.ProjectWorld(boss.Position, tileSize);
            if (plot.Contains(spot, 8f))
            {
                WorldBossMarker.Draw(batch, spot, 7f, 0f);
            }
        }

        if (world.Treasure.View is { IsHunting: true } hunt)
        {
            RectangleF area = plot.Area;
            TreasureCircle.Draw(batch, view.Project(hunt.CentreX + 0.5f, hunt.CentreY + 0.5f), hunt.RadiusTiles * view.PixelsPerTile, in area);
        }

        for (int i = 0; i < pings.Count; i++)
        {
            Vector2 at = view.Project(pings[i].TileX + 0.5f, pings[i].TileY + 0.5f);
            if (plot.Contains(at, 8f))
            {
                PartyPingMarkers.Draw(batch, at, 8f, pings[i].Kind);
            }
        }

        for (int i = 0; party is { } group && i < group.Members.Count; i++)
        {
            if (PartyMapMarkers.IsOnMap(group, i))
            {
                Vector2 at = view.ProjectWorld(new Vector2(group.Members[i].X, group.Members[i].Y), tileSize);
                if (plot.Contains(at, 8f))
                {
                    PartyMapMarkers.Draw(batch, at, 6f);
                }
            }
        }

        // Death marker & Player pins
        if (state.ShowPins)
        {
            if (way.LastDeathTile is (float dtx, float dty))
            {
                Vector2 dp = view.Project(dtx, dty);
                if (plot.Contains(dp, 8f))
                {
                    if (way.IsTrackingDeath)
                    {
                        batch.DrawCircle(dp, 9f, new ColorRgba(248, 82, 82, 220), 14, 1.4f);
                    }

                    MapPinGlyphs.DrawDeathMarker(batch, dp, 5.5f);
                }
            }

            ReadOnlyCollection<MapPinEntry> all = pins.All;
            for (int i = 0; i < all.Count; i++)
            {
                MapPinEntry pin = all[i];
                Vector2 pp = view.Project(pin.TileX, pin.TileY);
                if (!plot.Contains(pp, 8f))
                {
                    continue;
                }

                bool isRoute = pin.Id == way.ActivePinId;
                bool isSel = pin.Id == state.SelectedPinId;
                MapPinGlyphs.DrawPin(batch, pp, pin.Icon, 7.2f, isRoute, isSel);
            }
        }

        if (world is IWorldReadModel model && model.Quests.TryGetMarker(out QuestMarker quest))
        {
            Vector2 goal = view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f);
            if (quest.Kind == QuestMarkerKind.Area)
            {
                RectangleF area = plot.Area;
                QuestGoalGlyph.DrawArea(batch, goal, QuestMarker.AreaRadiusTiles * view.PixelsPerTile, in area);
            }

            if (plot.Contains(goal, 8f))
            {
                QuestGoalGlyph.Draw(batch, goal, 8f);
            }
        }

        Vector2 player = view.ProjectWorld(world.LocalPlayerInterpolatedPosition, tileSize);
        if (plot.Contains(player, 6f))
        {
            WorldMapPlayerMarker.Draw(batch, player, world.LocalFacingDirection);
        }
    }

    /// <summary>Draws the armed pin under the cursor, where a click would put it.</summary>
    public static void DrawGhost(GeometryBatch batch, WorldMapUiState state, in WorldMapPlot plot, Vector2 mouse)
    {
        if (state.ArmedPinIcon is MapPinIconKind armed && plot.Contains(mouse, 6f))
        {
            batch.DrawCircle(mouse, 11f, MapPinGlyphs.GetPinColor(armed) with { A = 190 }, 16, 1.3f);
            MapPinGlyphs.DrawPin(batch, mouse, armed, 6.5f);
        }
    }
}
