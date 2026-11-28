// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;

namespace Carbon.Application.World.Construction;

/// <summary>One player's build job and the last progress pushed to clients for it.</summary>
internal sealed class BuildJob
{
    public BuildJobKind Kind { get; set; }

    public int TileX { get; set; }

    public int TileY { get; set; }

    public int LastPushedBucket { get; set; } = -1;

    public ConstructionStage LastPushedStage { get; set; }

    /// <summary>Gets whether this is a construction job on the site anchored at (<paramref name="anchorX"/>, <paramref name="anchorY"/>).</summary>
    public bool IsConstructing(int anchorX, int anchorY) =>
        this.Kind == BuildJobKind.Construct && this.TileX == anchorX && this.TileY == anchorY;

    /// <summary>Clears any active construction or deconstruction job.</summary>
    public void Clear()
    {
        this.Kind = BuildJobKind.None;
        this.TileX = 0;
        this.TileY = 0;
        this.LastPushedBucket = -1;
        this.LastPushedStage = default;
    }
}
