// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Core;
using Carbon.Economy.Trading;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// Where and when the wandering trader calls (ADR-089): the village sites, cached and resolved a few at a time, and the
/// visit each has in a window. Call under the world lock.
/// </summary>
internal sealed class WanderingVisits(GameplayKey key, PointOfInterestResolver? landmarks, WorldTables tables)
{
    private readonly Dictionary<long, WanderingVillage?> _sites = new();

    /// <summary>Gets how long a window lasts; false when this world has no wandering trader.</summary>
    public bool TryGetWindowSeconds(out int windowSeconds)
    {
        windowSeconds = 0;
        if (landmarks is null || tables.Traders is not { } traders ||
            !traders.TryGet(TraderProfiles.Wanderer, out TraderProfile profile) ||
            profile.RestockSeconds < WanderingSchedule.VisitSeconds)
        {
            return false;
        }

        windowSeconds = profile.RestockSeconds;
        return true;
    }

    /// <summary>
    /// Gets the village of the site, or <see langword="null"/> for none or for one that waits for <paramref name="budget"/>.
    /// Only a world that has a window may ask.
    /// </summary>
    public WanderingVillage? VillageAt(int siteX, int siteY, ref int budget)
    {
        long site = Chunk2D.PackKey(siteX, siteY);
        if (_sites.TryGetValue(site, out WanderingVillage? village) || budget == 0)
        {
            return village;
        }

        budget--;
        PointOfInterest poi = landmarks!.GetSite(siteX, siteY);
        village = poi.Type.IsVillage()
            ? new WanderingVillage(poi, TraderKey.Of(poi.TileX, poi.TileY, TraderKey.WandererPost))
            : null;
        _sites[site] = village;
        return village;
    }

    /// <summary>Draws the visit of <paramref name="window"/>, once.</summary>
    public void VisitFor(WanderingVillage village, long window, int windowSeconds)
    {
        if (village.Window == window)
        {
            return;
        }

        village.Window = window;
        village.Told.Clear();
        village.Warned.Clear();
        village.HasVisit = WanderingSchedule.TryGetVisit(key, village.Key, window, windowSeconds, out long arrivesAt);
        village.ArrivesAt = arrivesAt;
    }
}
