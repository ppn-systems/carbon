// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Maps.Underworld;

namespace Carbon.App.Hud.Minimap;

/// <summary>
/// Places minimap markers. Sources are only what the client already holds: villages and shrines from the streamed chunks'
/// points of interest (seed-generated, drawn in the world anyway) and actors from the replicated area-of-interest list.
/// Nothing outside the AoI is shown, so the minimap reveals no more than the screen around it.
/// </summary>
internal static class MinimapIconCollector
{
    /// <summary>Pixels kept clear of the map edge so markers never straddle the frame.</summary>
    internal const float EdgeInset = 3f;

    /// <summary>Chunks beyond the view searched for villages, which then show as direction hints on the map rim.</summary>
    internal const int RimHintChunks = 4;

    /// <summary>Distance of rim hints inside the map's inscribed circle.</summary>
    internal const float RimHintInset = 7f;

    /// <summary>Moves <paramref name="point"/> onto the minimap's inscribed circle, in its direction from the centre.</summary>
    internal static Vector2 ClampToRim(in MinimapView view, Vector2 point)
    {
        Vector2 centre = new(view.MapRect.X + (view.MapRect.Width * 0.5f), view.MapRect.Y + (view.MapRect.Height * 0.5f));
        Vector2 offset = point - centre;
        float length = offset.Length();
        float rim = (view.MapRect.Width * 0.5f) - RimHintInset;
        return length <= rim || length < 0.001f ? point : centre + (offset * (rim / length));
    }

    /// <summary>Returns whether <paramref name="point"/> falls inside the circular minimap bounds shrunk by <paramref name="inset"/>.</summary>
    internal static bool IsInsideCircle(in MinimapView view, Vector2 point, float inset)
    {
        Vector2 centre = new(view.MapRect.X + (view.MapRect.Width * 0.5f), view.MapRect.Y + (view.MapRect.Height * 0.5f));
        float rim = MathF.Max(0f, (view.MapRect.Width * 0.5f) - inset);
        return Vector2.DistanceSquared(point, centre) <= rim * rim;
    }

    /// <summary>Fills <paramref name="destination"/> with markers inside <paramref name="view"/>; landmarks first (drawn under actors).</summary>
    /// <returns>The number of markers written.</returns>
    internal static int Collect(
        ChunkWorld2D? world,
        IReadOnlyList<RemoteEntityView> remotes,
        INpcCapabilityLookup npcs,
        ulong lockedTargetNetworkId,
        in MinimapView view,
        float tileSize,
        Span<MinimapIcon> destination,
        (int X, int Y)? balloon = null,
        IReadOnlyList<MapLandmark>? seen = null)
    {
        ArgumentNullException.ThrowIfNull(remotes);
        ArgumentNullException.ThrowIfNull(npcs);
        int count = 0;

        // Written first: it is the way out, so a crowded map must not drop it.
        if (balloon is (int balloonX, int balloonY) && destination.Length > 0)
        {
            Vector2 at = view.Project(balloonX + 0.5f, balloonY + 0.5f);
            destination[count++] = IsInsideCircle(in view, at, RimHintInset)
                ? new MinimapIcon(MinimapIconKind.Airship, at)
                : new MinimapIcon(MinimapIconKind.Airship, ClampToRim(in view, at), IsRimHint: true);
        }

        if (world is not null)
        {
            (int minX, int minY, int maxX, int maxY) = view.VisibleChunks();
            minX -= RimHintChunks;
            minY -= RimHintChunks;
            maxX += RimHintChunks;
            maxY += RimHintChunks;
            for (int cy = minY; cy <= maxY; cy++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    if (!world.Chunks.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
                    {
                        continue;
                    }

                    for (int i = 0; i < chunk.PointsOfInterest.Count && count < destination.Length; i++)
                    {
                        PointOfInterest poi = chunk.PointsOfInterest[i];

                        // A point of interest is listed by every chunk it overlaps: count it once, from its centre chunk.
                        if (Chunk2D.ToChunkCoord(poi.TileX) != cx || Chunk2D.ToChunkCoord(poi.TileY) != cy)
                        {
                            continue;
                        }

                        MinimapIconKind? kind = poi.Type.IsVillage()
                            ? MinimapIconKind.Village
                            : poi.Type == PointOfInterestKind.MountainShrine
                                ? MinimapIconKind.Shrine
                                : null;
                        if (kind is null)
                        {
                            continue;
                        }

                        Vector2 p = view.Project(poi.TileX + 0.5f, poi.TileY + 0.5f);
                        if (IsInsideCircle(in view, p, EdgeInset))
                        {
                            destination[count++] = new MinimapIcon(kind.Value, p);
                        }
                        else if (kind == MinimapIconKind.Village)
                        {
                            destination[count++] = new MinimapIcon(kind.Value, ClampToRim(in view, p), IsRimHint: true);
                        }
                    }

                }
            }

            count = AddSeenPlaces(seen, in view, minX, minY, maxX, maxY, destination, count);

            if (count < destination.Length &&
                world.Generator.CavePortalKind == StructureKind.CaveEntrance &&
                world.Generator.Caves is { } surfaceCaves)
            {
                (int minCellX, int minCellY) = CaveEntranceResolver.CellOfChunk(minX, minY);
                (int maxCellX, int maxCellY) = CaveEntranceResolver.CellOfChunk(maxX, maxY);
                for (int cellY = minCellY; cellY <= maxCellY && count < destination.Length; cellY++)
                {
                    for (int cellX = minCellX; cellX <= maxCellX && count < destination.Length; cellX++)
                    {
                        CaveEntranceSite site = surfaceCaves.GetCell(cellX, cellY);
                        if (!site.Exists)
                        {
                            continue;
                        }

                        int siteCx = Chunk2D.ToChunkCoord(site.TileX);
                        int siteCy = Chunk2D.ToChunkCoord(site.TileY);
                        if (siteCx < minX || siteCx > maxX || siteCy < minY || siteCy > maxY ||
                            !world.Chunks.TryGet(siteCx, siteCy, out Chunk2D? siteChunk) || siteChunk is null)
                        {
                            continue;
                        }

                        Vector2 p = view.Project(site.TileX + 0.5f, site.TileY + 0.5f);
                        destination[count++] = IsInsideCircle(in view, p, RimHintInset)
                            ? new MinimapIcon(MinimapIconKind.CaveEntrance, p)
                            : new MinimapIcon(MinimapIconKind.CaveEntrance, ClampToRim(in view, p), IsRimHint: true);
                    }
                }
            }

            if (count < destination.Length &&
                world.Generator.CavePortalKind == StructureKind.CaveExit &&
                world.Generator.Caves is { } cavernCaves)
            {
                (int cellX, int cellY) = CaveEntranceResolver.CellOfTile((int)MathF.Floor(view.CenterTileX), (int)MathF.Floor(view.CenterTileY));
                CaveEntranceSite exitSite = cavernCaves.GetCell(cellX, cellY);
                if (exitSite.Exists)
                {
                    Vector2 p = view.Project(exitSite.TileX + 0.5f, exitSite.TileY + 0.5f);
                    destination[count++] = IsInsideCircle(in view, p, RimHintInset)
                        ? new MinimapIcon(MinimapIconKind.CaveExit, p)
                        : new MinimapIcon(MinimapIconKind.CaveExit, ClampToRim(in view, p), IsRimHint: true);
                }
            }

            if (count < destination.Length &&
                world.Generator.CavePortalKind == StructureKind.DeepAscent &&
                world.Generator is IDeepShaftSites ascents &&
                TryPointToAscent(ascents, in view, out Vector2 ascent))
            {
                destination[count++] = new MinimapIcon(MinimapIconKind.DeepAscent, ascent, IsRimHint: true);
            }
        }

        for (int i = 0; i < remotes.Count && count < destination.Length; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is EntityKind.LootDrop or EntityKind.Projectile or EntityKind.Pet)
            {
                continue;
            }

            Vector2 p = view.ProjectWorld(r.Position, tileSize);
            if (IsInsideCircle(in view, p, EdgeInset))
            {
                destination[count++] = new MinimapIcon(Classify(in r, npcs), p, r.NetworkId != 0 && r.NetworkId == lockedTargetNetworkId);
            }
        }

        return count;
    }

    // The way up out of the underworld is pointed at from the rim while the nearest ascent is outside the circle; one in
    // sight is drawn as a place seen is.
    private static bool TryPointToAscent(IDeepShaftSites ascents, in MinimapView view, out Vector2 hint)
    {
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile((int)MathF.Floor(view.CenterTileX), (int)MathF.Floor(view.CenterTileY));
        float nearest = float.MaxValue;
        (int X, int Y) best = default;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!ascents.TryGetDeepShaft(cellX + dx, cellY + dy, out (int TileX, int TileY) tile))
                {
                    continue;
                }

                float distance = Vector2.DistanceSquared(new(tile.TileX + 0.5f, tile.TileY + 0.5f), new(view.CenterTileX, view.CenterTileY));
                if (distance < nearest)
                {
                    nearest = distance;
                    best = tile;
                }
            }
        }

        Vector2 p = view.Project(best.X + 0.5f, best.Y + 0.5f);
        hint = ClampToRim(in view, p);
        return nearest < float.MaxValue && !IsInsideCircle(in view, p, RimHintInset);
    }

    // Only what the explored map holds, so none is marked before it is seen (ADR-187 D13, ADR-194 D10); held at the rim
    // as a cave's mouth is.
    private static int AddSeenPlaces(
        IReadOnlyList<MapLandmark>? seen, in MinimapView view, int minX, int minY, int maxX, int maxY,
        Span<MinimapIcon> destination, int count)
    {
        for (int i = 0; seen is not null && i < seen.Count && count < destination.Length; i++)
        {
            MapLandmark place = seen[i];
            int chunkX = Chunk2D.ToChunkCoord(place.TileX);
            int chunkY = Chunk2D.ToChunkCoord(place.TileY);
            if (place.Type.IsMinimapSignFromExploredMap() && chunkX >= minX && chunkX <= maxX && chunkY >= minY && chunkY <= maxY)
            {
                Vector2 p = view.Project(place.TileX + 0.5f, place.TileY + 0.5f);
                MinimapIconKind kind = MapSign.Of(place.Type).Icon;
                destination[count++] = IsInsideCircle(in view, p, RimHintInset)
                    ? new MinimapIcon(kind, p)
                    : new MinimapIcon(kind, ClampToRim(in view, p), IsRimHint: true);
            }
        }

        return count;
    }

    /// <summary>Returns the marker kind of a replicated actor (NPC roles and monster rank as the session reports them).</summary>
    internal static MinimapIconKind Classify(in RemoteEntityView entity, INpcCapabilityLookup npcs)
    {
        switch (entity.Kind)
        {
            case EntityKind.Player:
                return MinimapIconKind.Player;
            case EntityKind.Npc:
                if (entity.ArchetypeId == WanderingTraderNpc.ArchetypeId)
                {
                    return MinimapIconKind.WanderingTrader;
                }

                NpcCapabilities caps = npcs.GetNpcCapabilities(entity.ArchetypeId);
                return (caps & NpcCapabilities.ForgeArtisan) != 0
                    ? MinimapIconKind.Blacksmith
                    : (caps & NpcCapabilities.Trader) != 0 ? MinimapIconKind.Trader : MinimapIconKind.Npc;
            case EntityKind.Monster:
                return entity.Rank switch
                {
                    MonsterRank.Boss or MonsterRank.Mythic => MinimapIconKind.MonsterBoss,
                    MonsterRank.Elite or MonsterRank.Champion => MinimapIconKind.MonsterElite,
                    MonsterRank.Normal or MonsterRank.Veteran or _ => MinimapIconKind.Monster,
                };
            case EntityKind.Projectile:
            case EntityKind.LootDrop:
            case EntityKind.Pet:
            default:
                return MinimapIconKind.Monster;
        }
    }
}
