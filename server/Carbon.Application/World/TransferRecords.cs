// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.FastTravel;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Travel;

namespace Carbon.Application.World;

/// <summary>The record a traveller enters the next world with: where they stand and which place they come back to.</summary>
internal static class TransferRecords
{
    /// <summary>Builds the record for a journey from <paramref name="source"/> to <paramref name="target"/>.</summary>
    /// <param name="source">The world left.</param>
    /// <param name="target">The world entered.</param>
    /// <param name="snapshot">The traveller's record as they left.</param>
    /// <param name="left">Where they stood.</param>
    /// <param name="journey">The journey.</param>
    /// <param name="way">The way used, when the journey goes by one of a mine.</param>
    public static CharacterRecord Next(
        AuthoritativeWorld source,
        AuthoritativeWorld target,
        CharacterRecord snapshot,
        Vector2 left,
        in WorldJourney journey,
        in CaveWay way)
    {
        CharacterRecord next = journey.Destination is { } explicitPosition
            ? At(snapshot, target, explicitPosition)
            : way.Site.Exists
                ? way.Structure is StructureKind.DeepShaft or StructureKind.DeepAscent
                    ? ThroughShaft(target, snapshot, in way)
                    : ThroughCave(source, target, snapshot, way.Site)
                : ByDefault(source, target, snapshot, left, journey.Purpose);

        // ADR-187 D7: asked of every journey into the town, whatever its purpose.
        Vector2? remembered = ReturnPlaceRule.Remember(
            source.WorldKind,
            source.IsWarWorld || source.IsTowerWorld || source.IsRiftWorld,
            target.WorldKind,
            left,
            journey.Landmark ?? journey.PortalTile,
            source.TileSize);
        return remembered is not { } place
            ? next
            : next with { ReturnWorldId = source.WorldId, ReturnPositionX = place.X, ReturnPositionY = place.Y, HasReturnPosition = true };
    }

    private static CharacterRecord At(CharacterRecord snapshot, AuthoritativeWorld target, Vector2 position) =>
        snapshot with { WorldId = target.WorldId, PositionX = position.X, PositionY = position.Y };

    private static CharacterRecord ThroughCave(
        AuthoritativeWorld source, AuthoritativeWorld target, CharacterRecord snapshot, in CaveEntranceSite site)
    {
        if (target.IsUnderground)
        {
            (float cavernX, float cavernY) = site.GetUndergroundLandingPosition(target.TileSize);
            CharacterRecord below = At(snapshot, target, new Vector2(cavernX, cavernY));

            // ADR-227 D4: the way home is written on entering from the surface, and kept on the way further down.
            if (source.WorldKind != WorldKind.Overworld)
            {
                return below;
            }

            (float surfaceX, float surfaceY) = site.GetSurfaceReturnPosition(source.TileSize);
            return below with
            {
                ReturnWorldId = source.WorldId,
                ReturnPositionX = surfaceX,
                ReturnPositionY = surfaceY,
                HasReturnPosition = true,
            };
        }

        (float exitX, float exitY) = site.GetSurfaceReturnPosition(target.TileSize);
        return At(snapshot, target, new Vector2(exitX, exitY));
    }

    // ADR-227 D2, D4: the same tile of the other world. The way home is kept going down, and set to the mouth of the mine
    // one comes up in.
    private static CharacterRecord ThroughShaft(AuthoritativeWorld target, CharacterRecord snapshot, in CaveWay way)
    {
        CharacterRecord next = target.TryGetDeepLanding(way.Site, out Vector2 landing)
            ? At(snapshot, target, landing)
            : At(snapshot, target, target.DefaultSpawnWorldPosition);
        if (way.SurfaceWorldId is not { } surface)
        {
            return next;
        }

        (float x, float y) = way.Site.GetSurfaceReturnPosition(target.TileSize);
        return next with { ReturnWorldId = surface, ReturnPositionX = x, ReturnPositionY = y, HasReturnPosition = true };
    }

    private static CharacterRecord ByDefault(
        AuthoritativeWorld source, AuthoritativeWorld target, CharacterRecord snapshot, Vector2 left, WorldTransferPurpose purpose)
    {
        if (target.IsUnderground)
        {
            (int fromX, int fromY) = TileSpace.TileOf(left, MathF.Max(1f, source.TileSize));
            if (target.TryFindNearestCaveSite(fromX, fromY, out CaveEntranceSite nearest))
            {
                // Beside the ladder of a mine, or beside the ascent under it.
                if (target.IsDeep && target.TryGetDeepLanding(in nearest, out Vector2 ascent))
                {
                    return At(snapshot, target, ascent);
                }

                return ThroughCave(source, target, snapshot, in nearest);
            }
        }

        BalloonArrivals arrivals = target.Features.BalloonArrivals;
        if (purpose == WorldTransferPurpose.Balloon && target.WorldKind == WorldKind.TownHub)
        {
            return At(snapshot, target, arrivals.AtDock());
        }

        bool down = source.WorldKind == WorldKind.TownHub && target.WorldKind == WorldKind.Overworld;
        if (target.WorldKind != WorldKind.TownHub &&
            snapshot.HasReturnPosition &&
            string.Equals(snapshot.ReturnWorldId, target.WorldId, StringComparison.OrdinalIgnoreCase) &&
            arrivals.TryFindNearest(new Vector2(snapshot.ReturnPositionX, snapshot.ReturnPositionY), out Vector2 position))
        {
            return At(snapshot, target, position);
        }

        return At(snapshot, target, down ? arrivals.AtSpawnBalloon() : target.DefaultSpawnWorldPosition);
    }
}
