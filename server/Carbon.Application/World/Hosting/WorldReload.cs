// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;

namespace Carbon.Application.World.Hosting;

/// <summary>Switches a running world to the tables of a new config snapshot (ADR-014 hot reload).</summary>
internal sealed class WorldReload(RulesReload rules, CharacterReload characters, ConditionReload conditions, LandReload land)
{
    /// <summary>
    /// Applies the snapshot in this order; a part that is <see langword="null"/> stays as it is, but for the economy,
    /// whose absence keeps the item rules. Call under the world lock.
    /// </summary>
    public void ApplyLocked(WorldCatalogSnapshot snapshot)
    {
        rules.ApplyLocked(snapshot);
        characters.ApplyLocked(snapshot);
        conditions.ApplyLocked(snapshot);
        land.ApplyLocked(snapshot);
    }
}
