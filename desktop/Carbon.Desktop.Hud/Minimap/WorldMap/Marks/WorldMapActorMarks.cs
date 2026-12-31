// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>
/// The marks of the figures in the world: monsters and townsfolk. Below a zoom a village's sign stands for the traders and
/// smiths beside it.
/// </summary>
internal static class WorldMapActorMarks
{
    private const float FolkMinPixelsPerTile = 6f;
    private const float FolkSignTiles = 24f;

    public static void Add(
        MapMarkList list, in MapSources from, IWorldTerrainView terrain, INpcCapabilityLookup npcs, in WorldMapView view, in WorldMapPlot plot)
    {
        float tileSize = MathF.Max(1f, terrain.ChunkWorld.TileSize);
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind is Contracts.Entities.Presence.EntityKind.LootDrop or Contracts.Entities.Presence.EntityKind.Projectile or Contracts.Entities.Presence.EntityKind.Pet)
            {
                continue;
            }

            MinimapIconKind kind = MinimapIconCollector.Classify(in remote, npcs);
            bool isFolk = kind is MinimapIconKind.Trader or MinimapIconKind.Blacksmith or MinimapIconKind.Npc;
            if (isFolk ? !from.State.ShowLandmarks : !from.State.ShowMonsters)
            {
                continue;
            }

            Vector2 at = view.ProjectWorld(remote.Position, tileSize);
            if (!plot.Contains(at, 6f) || (kind is MinimapIconKind.Trader or MinimapIconKind.Blacksmith && IsSpokenFor(in from, remote.Position / tileSize, in view, in plot)))
            {
                continue;
            }

            float half = ActorHalf(kind);
            list.Add(new MapMark(MapMarkKind.Actor, MapIconRank.Of(kind), at, new Vector2(half)) { Variant = (byte)kind });
        }
    }

    private static float ActorHalf(MinimapIconKind kind)
    {
        if (kind == MinimapIconKind.MonsterBoss)
        {
            return 9f;
        }

        return kind is MinimapIconKind.WanderingTrader or MinimapIconKind.MonsterElite ? 6f : 4.5f;
    }

    private static bool IsSpokenFor(in MapSources from, Vector2 tile, in WorldMapView view, in WorldMapPlot plot)
    {
        if (view.PixelsPerTile >= FolkMinPixelsPerTile)
        {
            return false;
        }

        IReadOnlyList<MapLandmark> places = from.Chunks.Landmarks;
        for (int i = 0; i < places.Count; i++)
        {
            MapLandmark place = places[i];
            Vector2 sign = new(place.TileX + 0.5f, place.TileY + 0.5f);
            if (place.Type.IsVillage() && Vector2.DistanceSquared(tile, sign) <= FolkSignTiles * FolkSignTiles &&
                plot.Contains(view.Project(sign.X, sign.Y), WorldMapMarkCollector.PlaceMargin))
            {
                return true;
            }
        }

        return false;
    }
}
