// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction;

/// <summary>One player's build job, the frames that wait, and what was last told to clients about it.</summary>
internal sealed class BuildJob
{
    /// <summary>Gets the frames waiting for this builder, next first.</summary>
    public BuilderBacklog Queue { get; } = new();

    public BuildJobKind Kind { get; set; }

    public int TileX { get; set; }

    public int TileY { get; set; }

    public int LastPushedBucket { get; set; } = -1;

    public ConstructionStage LastPushedStage { get; set; }

    /// <summary>Gets or sets the reason of a pause the builder has been told, for the work at hand.</summary>
    public BuildOutcomeCode? ToldPause { get; set; }

    /// <summary>Gets whether this is a construction job on the site anchored at (<paramref name="anchorX"/>, <paramref name="anchorY"/>).</summary>
    public bool IsConstructing(int anchorX, int anchorY) =>
        this.Kind == BuildJobKind.Construct && this.TileX == anchorX && this.TileY == anchorY;

    /// <summary>Clears any active construction or deconstruction job and queued continuation sites.</summary>
    public void Clear()
    {
        this.Kind = BuildJobKind.None;
        this.TileX = 0;
        this.TileY = 0;
        this.LastPushedBucket = -1;
        this.LastPushedStage = default;
        this.ToldPause = null;
        this.Queue.Clear();
    }
}
