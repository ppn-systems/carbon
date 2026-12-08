// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Simulation.Spatial;

namespace Carbon.Creatures.Components;

/// <summary>
/// Unmanaged tag + runtime data of a data-driven monster instance.
/// </summary>
/// <param name="MonsterIndex">Index into <see cref="Definitions.MonsterCatalog"/>.</param>
/// <param name="Level">Scaled level.</param>
/// <param name="IsElite">Whether this is an elite variant.</param>
/// <param name="Damage">Scaled base damage (multiplied per attack profile).</param>
/// <param name="SpawnCell">Spawner density cell that owns this monster.</param>
/// <param name="Rank">Rolled threat/elite rank (<c>Normal..Boss</c>, ADR-048).</param>
/// <param name="AffixMask">Server-only champion affixes, one bit per <c>spawning.json → ranks.affixes</c> entry.</param>
/// <param name="Traits">Server-only per-instance trait flags rolled at spawn.</param>
public readonly record struct MonsterComponent(
    ushort MonsterIndex,
    int Level,
    bool IsElite,
    float Damage,
    CellCoord SpawnCell,
    MonsterRank Rank = MonsterRank.Normal,
    byte AffixMask = 0,
    MonsterTraits Traits = MonsterTraits.None);
