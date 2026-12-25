// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The marks of the figures in the world: monsters and townsfolk. Below a zoom a village's sign stands for the traders and
/// smiths beside it.
/// </summary>
internal static class WorldMapActorMarks
{
    private const float FolkMinPixelsPerTile = 6f;
    private const float FolkReachTiles = 24f;

    public static void Add(MapMarkList list, in MapSources from, in WorldMapView view, in WorldMapPlot plot)
    {
        float tileSize = MathF.Max(1f, from.World.ChunkWorld.TileSize);
        IReadOnlyList<RemoteEntityView> remotes = from.World.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind is Contracts.Entities.EntityKind.LootDrop or Contracts.Entities.EntityKind.Projectile or Contracts.Entities.EntityKind.Pet)
            {
                continue;
            }

            MinimapIconKind kind = MinimapIconCollector.Classify(in remote, from.World);
            bool isFolk = kind is MinimapIconKind.Trader or MinimapIconKind.Blacksmith or MinimapIconKind.Npc;
            if (isFolk ? !from.State.ShowLandmarks : !from.State.ShowMonsters)
            {
                continue;
            }

            Vector2 at = view.ProjectWorld(remote.Position, tileSize);
            if (!plot.Contains(at, 6f) || (kind is MinimapIconKind.Trader or MinimapIconKind.Blacksmith && IsSpokenFor(in from, remote.Position / tileSize, view.PixelsPerTile)))
            {
                continue;
            }

            float half = ActorHalf(kind);
            list.Add(new MapMark(MapMarkKind.Actor, isFolk ? MapMarkRank.Folk : MapMarkRank.Monster, at, new Vector2(half)) { Variant = (byte)kind });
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

    private static bool IsSpokenFor(in MapSources from, Vector2 tile, float pixelsPerTile)
    {
        if (pixelsPerTile >= FolkMinPixelsPerTile)
        {
            return false;
        }

        IReadOnlyList<MapLandmark> places = from.Chunks.Landmarks;
        for (int i = 0; i < places.Count; i++)
        {
            MapLandmark place = places[i];
            if (place.Type.IsVillage() && Vector2.DistanceSquared(tile, new Vector2(place.TileX + 0.5f, place.TileY + 0.5f)) <= FolkReachTiles * FolkReachTiles)
            {
                return true;
            }
        }

        return false;
    }
}
