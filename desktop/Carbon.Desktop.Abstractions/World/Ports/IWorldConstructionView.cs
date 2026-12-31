// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>
/// Read-only structure catalog, construction markers, and placement preview query port (ISP).
/// </summary>
public interface IWorldConstructionView
{
    /// <summary>Gets the build reach in tiles (<c>structures.json → placementReachTiles</c>), which the server enforces.</summary>
    float BuildReachTiles { get; }

    /// <summary>Gets the server-synced structure catalog (<c>structures.json</c>), or <see langword="null"/> before first sync.</summary>
    StructureCatalog? StructureDefinitions => null;

    /// <summary>
    /// Copies the construction sites and deconstructions currently known to the client (render-only snapshot).
    /// </summary>
    /// <param name="destination">Cleared and filled with the markers.</param>
    void CopyConstructionMarkers(List<ConstructionMarker> destination);

    /// <summary>
    /// Previews a blueprint placement with the same rules the server applies (<see cref="PlacementRule.Validate(int, int, StructureKind, StructureRotation)"/>)
    /// against the client's copy of the world. The server re-validates every request.
    /// </summary>
    /// <param name="tileX">Anchor world tile X.</param>
    /// <param name="tileY">Anchor world tile Y.</param>
    /// <param name="type">Structure type.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <param name="width">Rotated footprint width.</param>
    /// <param name="height">Rotated footprint height.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> or the first rule the placement breaks.</returns>
    BuildOutcomeCode PreviewPlacement(int tileX, int tileY, StructureKind type, StructureRotation rotation, out int width, out int height);
}
