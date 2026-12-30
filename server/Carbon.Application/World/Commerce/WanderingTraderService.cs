// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Maps.Landmarks;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// The wandering trader of the Overworld (ADR-089): once a second it looks at the villages within notice range of each
/// player, tells each player of the trader there, and adds or removes the trader at the village. A tick between visits
/// allocates nothing and nothing walks the whole map. Call under the world lock.
/// </summary>
internal sealed class WanderingTraderService(
    PlayerRegistry players,
    WorldSimulation simulation,
    WanderingVisits visits,
    WanderingStall stall,
    WanderingNews news,
    TimeProvider time,
    float tileSize)
{
    /// <summary>Tiles from the village centre within which players are told (ADR-089 D3).</summary>
    public const int NoticeRadiusTiles = 400;

    /// <summary>Most village sites resolved for the first time in one update.</summary>
    private const int SiteBudget = 4;

    /// <summary>Removes departed traders, then notifies and spawns around every player. Run about once a second.</summary>
    public void UpdateLocked()
    {
        if (!visits.TryGetWindowSeconds(out int windowSeconds))
        {
            return;
        }

        long now = time.GetUtcNow().ToUnixTimeSeconds();
        stall.RemoveDeparted(now);

        long window = now / windowSeconds;
        int budget = SiteBudget;
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            PlayerState state = kvp.Value;
            if (!simulation.Entities.IsAlive(state.Entity) || !simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 tile = simulation.Entities.GetTransform(state.Entity).Position / tileSize;
            int minX = SiteOf(tile.X - NoticeRadiusTiles);
            int maxX = SiteOf(tile.X + NoticeRadiusTiles);
            int minY = SiteOf(tile.Y - NoticeRadiusTiles);
            int maxY = SiteOf(tile.Y + NoticeRadiusTiles);
            for (int sy = minY; sy <= maxY; sy++)
            {
                for (int sx = minX; sx <= maxX; sx++)
                {
                    if (visits.VillageAt(sx, sy, ref budget) is not { } village ||
                        Vector2.DistanceSquared(tile, village.Center) > NoticeRadiusTiles * (float)NoticeRadiusTiles)
                    {
                        continue;
                    }

                    visits.VisitFor(village, window, windowSeconds);
                    if (!village.IsPresent(now))
                    {
                        continue;
                    }

                    news.Notify(village, state, now);
                    stall.Arrive(village);
                }
            }
        }
    }

    private static int SiteOf(float tile) => (int)MathF.Floor(tile / PointOfInterestResolver.SiteSize);
}
