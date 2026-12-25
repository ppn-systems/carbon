// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>The cells of the routing grid that hold lakes, as a rectangle with both ends included.</summary>
internal readonly record struct LakeExtent(int MinCx, int MaxCx, int MinCy, int MaxCy)
{
    public bool IsEmpty => this.MaxCx < 0;
}
