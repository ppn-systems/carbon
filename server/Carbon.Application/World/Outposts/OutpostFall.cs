// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core.Persistence;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Outposts;

/// <summary>What a fallen banner brings (ADR-205 D6, D7). Call under the world lock.</summary>
internal sealed class OutpostFall(
    OutpostGarrisons garrisons,
    OutpostCrowd crowd,
    OutpostSpoils spoils,
    ChunkWorld2D chunkWorld,
    DirtyChunks unsaved,
    OutpostFreedNews news)
{
    /// <summary>Frees the place, once.</summary>
    public void Bring(OutpostPlace place)
    {
        crowd.NoteFighters(place);
        if (!place.State.TryFree())
        {
            return;
        }

        OutpostSite site = place.Site;
        OutpostRuin.Release(chunkWorld, in site);
        this.Save(in site);
        spoils.Uncover(place);
        garrisons.Rout(place);
        news.Spread(place);
    }

    // Every chunk the place reaches is saved: each holds the marks of its own tiles.
    private void Save(in OutpostSite site)
    {
        const int Reach = OutpostLayouts.Reach;
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(-Reach, -Reach), (Reach, -Reach), (-Reach, Reach), (Reach, Reach)])
        {
            unsaved.MarkTileDirty(site.TileX + dx, site.TileY + dy);
        }
    }
}
