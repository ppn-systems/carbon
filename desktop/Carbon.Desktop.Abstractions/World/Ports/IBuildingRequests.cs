// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>
/// What the player asks the server to do to a building. Each answers whether the request was sent: what the client can
/// see would be refused is not asked. The server judges.
/// </summary>
public interface IBuildingRequests
{
    /// <summary>Asks the server to place a blueprint of <paramref name="structureType"/> at the target world tile when holding a matching kit.</summary>
    bool TryPlaceStructure(int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North);

    /// <summary>Asks the server to place a dragged batch of blueprints (up to 32 tiles) of one type and rotation.</summary>
    bool TryPlaceStructureBatch(ReadOnlySpan<(int X, int Y)> tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North);

    /// <summary>
    /// Asks the server to open or close the door at a world tile. The caller picks the door
    /// (<see cref="Carbon.Desktop.Abstractions.World.Exploration.InteractionTargeting.SelectNearest"/>); the server checks the range.
    /// </summary>
    bool TryToggleDoor(int tileX, int tileY);

    /// <summary>Asks the server to demolish what stands at <paramref name="aimWorldPosition"/>; without a link nothing changes.</summary>
    bool TryDemolishStructure(Vector2 aimWorldPosition);

    /// <summary>Requests starting or continuing repairs on the owned structure at the tile.</summary>
    bool TryRepairStructure(int tileX, int tileY);

    /// <summary>Requests uninstalling a minifiable structure at the tile, returning its materials and kit.</summary>
    bool TryUninstallStructure(int tileX, int tileY);

    /// <summary>Requests marking or clearing a no-roof zone at the tile.</summary>
    bool TryToggleNoRoof(int tileX, int tileY, bool noRoof);

    /// <summary>Requests granting or revoking shared build/door access for another character.</summary>
    bool TryUpdateBuildPermission(string targetCharacterName, bool allow);
}
