// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming.PropEditing;

namespace Carbon.Maps.Streaming;

/// <summary>What the barriers of a ray of sight and of a way read, gathered so that a barrier holds one reference.</summary>
internal sealed class RayTerrain(
    TileGround ground,
    BuildingGrid buildings,
    WorldProps props,
    CliffSurface surface,
    TileWalkabilityGrid walkability)
{
    public TileGround Ground => ground;

    public BuildingGrid Buildings => buildings;

    public WorldProps Props => props;

    public CliffSurface Surface => surface;

    public TileWalkabilityGrid Walkability => walkability;
}
