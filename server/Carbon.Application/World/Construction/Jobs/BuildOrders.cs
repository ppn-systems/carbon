// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>
/// The order of a builder's work: a new order goes to the front and the frame it replaces goes to the head of the queue,
/// whenever the work at hand ends the next frame is taken up, and a builder who goes leaves none behind. Called only
/// under the world lock.
/// </summary>
internal sealed class BuildOrders(ConstructionEngine building, ConstructionFeed feed, PlayerRegistry players) : IBuildEnd
{
    /// <summary>
    /// Gets whether an order for the work on <paramref name="anchorX"/>, <paramref name="anchorY"/> fits: it does unless
    /// it would push the frame at work into a full queue.
    /// </summary>
    public bool Fits(BuildJob job, int anchorX, int anchorY) =>
        !job.Queue.IsFull || !this.HasFrameAtWork(job) || job.IsConstructing(anchorX, anchorY) || job.Queue.Contains(anchorX, anchorY);

    /// <summary>Gets whether a further frame of one drag can wait behind the work at hand.</summary>
    public static bool FitsBehind(BuildJob job, int anchorX, int anchorY) => !job.Queue.IsFull || job.Queue.Contains(anchorX, anchorY);

    /// <summary>Makes the work the builder's at once; the frame it replaces is next.</summary>
    public void Take(BuildJob job, BuildJobKind kind, int anchorX, int anchorY)
    {
        bool sameFrame = kind == BuildJobKind.Construct && job.IsConstructing(anchorX, anchorY);
        if (kind == BuildJobKind.Construct)
        {
            _ = job.Queue.Remove(anchorX, anchorY);
        }

        if (sameFrame)
        {
            return;
        }

        if (this.HasFrameAtWork(job))
        {
            _ = job.Queue.TryInsert(0, job.TileX, job.TileY);
        }

        this.Start(job, kind, anchorX, anchorY);
    }

    /// <summary>Puts a further frame of one drag in line, at <paramref name="position"/> ahead of what waited before.</summary>
    public static void QueueBehind(BuildJob job, int position, int anchorX, int anchorY)
    {
        if (!job.IsConstructing(anchorX, anchorY))
        {
            _ = job.Queue.TryInsert(position, anchorX, anchorY);
        }
    }

    /// <summary>Forgets the work on a tile where nothing is left to do; the work at hand there makes way for the next.</summary>
    public void Drop(BuildJob job, int anchorX, int anchorY)
    {
        _ = job.Queue.Remove(anchorX, anchorY);
        if (job.Kind != BuildJobKind.None && job.TileX == anchorX && job.TileY == anchorY)
        {
            this.Next(job);
        }
    }

    /// <summary>Takes up the next waiting frame that still stands, or leaves the builder without work.</summary>
    public void Next(BuildJob job)
    {
        while (job.Queue.TryTake(out int nextX, out int nextY))
        {
            if (building.SiteBook.TryGetSiteAt(nextX, nextY, out int ax, out int ay, out _))
            {
                this.Start(job, BuildJobKind.Construct, ax, ay);
                feed.SiteProgress(job, ax, ay, force: true);
                return;
            }
        }

        job.Kind = BuildJobKind.None;
    }

    /// <summary>Ends all work of a builder who goes: one who died, lost the link or left the world.</summary>
    public void End(BuildJob job)
    {
        if (job.Kind == BuildJobKind.Deconstruct)
        {
            this.EndBar(job);
        }

        job.Clear();
    }

    private bool HasFrameAtWork(BuildJob job) =>
        job.Kind == BuildJobKind.Construct && building.SiteBook.TryGetSiteAt(job.TileX, job.TileY, out _, out _, out _);

    // A piece left half taken down loses its progress bar on clients, unless another builder is at it.
    private void EndBar(BuildJob job)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            BuildJob other = pair.Value.Build;
            if (other != job && !pair.Value.IsDead && other.Kind == BuildJobKind.Deconstruct &&
                other.TileX == job.TileX && other.TileY == job.TileY)
            {
                return;
            }
        }

        feed.Change(
            Footprint.Tile(job.TileX, job.TileY),
            StructureKind.None,
            StructureRotation.North,
            ConstructionStage.Removed,
            0f,
            isDeconstruction: true);
    }

    private void Start(BuildJob job, BuildJobKind kind, int anchorX, int anchorY)
    {
        if (job.Kind == BuildJobKind.Deconstruct &&
            (kind != BuildJobKind.Deconstruct || job.TileX != anchorX || job.TileY != anchorY))
        {
            this.EndBar(job);
        }

        job.Kind = kind;
        job.TileX = anchorX;
        job.TileY = anchorY;
        job.LastPushedBucket = -1;
        job.LastPushedStage = ConstructionStage.None;
    }
}
