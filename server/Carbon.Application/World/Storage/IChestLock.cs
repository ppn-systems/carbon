// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World.Storage;

/// <summary>
/// What a feature that shuts one kind of chest hands to <see cref="ChestAccess"/>. A lock stands in its feature's area, which
/// reads what chests hold, so the access cannot name it. Call under the world lock.
/// </summary>
internal interface IChestLock
{
    /// <summary>Gets the kind of chest this lock shuts.</summary>
    StructureKind Seals { get; }

    /// <summary>Gets whether the chest on the tile is shut.</summary>
    bool IsShut(int tileX, int tileY);
}
