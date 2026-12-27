// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Caverns.Kinds;

/// <summary>Something lying about a kind's floor.</summary>
internal sealed class MineScatterDocument
{
    public string? Prop { get; init; }

    public float Chance { get; init; }

    public bool NearWall { get; init; }
}
