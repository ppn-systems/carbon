// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Defence;

/// <summary>What a raid may do to a structure (ADR-096 D4).</summary>
public static class SiegeRules
{
    /// <summary>Gets whether a structure takes no harm in a raid: a chest.</summary>
    public static bool NeverBreaks(StructureKind kind) => kind is StructureKind.WoodChest or StructureKind.CryptChest or StructureKind.MinerCache or StructureKind.OldChest or StructureKind.SeaChest;

    /// <summary>Gets whether a structure broken in a raid is built again: a trap is spent and a post is lost.</summary>
    public static bool IsRebuilt(StructureKind kind) => kind is not (StructureKind.SpikeTrap or StructureKind.GuardPost);

    /// <summary>Gets whether a monster of a raid attacks a structure in its way: a wall or a door, never a chest.</summary>
    public static bool MayBeStruck(in StructureTile tile) =>
        !tile.IsDestroyed && (tile.IsSolid || tile.Category == StructureCategory.Door) && !NeverBreaks(tile.Type);

    /// <summary>Gets what one blow of a monster does to a structure: its attack, and no less than the least a blow does.</summary>
    public static float StructureDamage(float attackDamage) => MathF.Max(10f, attackDamage);
}
