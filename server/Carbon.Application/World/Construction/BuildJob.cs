// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Building.Construction;

namespace Carbon.Application.World.Construction;

/// <summary>One player's build job, bounded queued drag sites, and the last progress pushed to clients for it.</summary>
internal sealed class BuildJob
{
    public const int MaxQueuedSites = 32;

    private readonly Queue<(int TileX, int TileY)> _pendingSites = new();

    public BuildJobKind Kind { get; set; }

    public int TileX { get; set; }

    public int TileY { get; set; }

    public int LastPushedBucket { get; set; } = -1;

    public ConstructionStage LastPushedStage { get; set; }

    /// <summary>Gets whether this is a construction job on the site anchored at (<paramref name="anchorX"/>, <paramref name="anchorY"/>).</summary>
    public bool IsConstructing(int anchorX, int anchorY) =>
        this.Kind == BuildJobKind.Construct && this.TileX == anchorX && this.TileY == anchorY;

    /// <summary>Queues a placed site anchor for automatic continuation once the active site finishes.</summary>
    public void EnqueuePendingSite(int anchorX, int anchorY)
    {
        if (_pendingSites.Count >= MaxQueuedSites)
        {
            return;
        }

        _pendingSites.Enqueue((anchorX, anchorY));
    }

    /// <summary>Dequeues the next queued site anchor if any remain.</summary>
    public bool TryDequeuePendingSite(out int anchorX, out int anchorY)
    {
        if (_pendingSites.TryDequeue(out (int TileX, int TileY) next))
        {
            anchorX = next.TileX;
            anchorY = next.TileY;
            return true;
        }

        anchorX = 0;
        anchorY = 0;
        return false;
    }

    /// <summary>Clears any active construction or deconstruction job and queued continuation sites.</summary>
    public void Clear()
    {
        this.Kind = BuildJobKind.None;
        this.TileX = 0;
        this.TileY = 0;
        this.LastPushedBucket = -1;
        this.LastPushedStage = default;
        _pendingSites.Clear();
    }
}
