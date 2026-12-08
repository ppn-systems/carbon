// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Catalog.Actors;

/// <summary>
/// Domain policy resolving pack-rally effects triggered by monster attack utilities.
/// </summary>
public static class MonsterRallyPolicy
{
    private static readonly MonsterRallySpec s_deathKnightRally = new(
        CasterArchetypeId: WorldActorCatalog.DeathKnight,
        RadiusPx: 160f,
        HealMaxHealthRatio: 0.10f,
        StatusEffectKey: "war_haste",
        StatusLevel: 1,
        EligibleAllyArchetypeIds:
        [
            WorldActorCatalog.WildSlime,
            WorldActorCatalog.SlimeKing,
            WorldActorCatalog.DeathKnight,
        ]);

    /// <summary>Tries to resolve a rally specification for <paramref name="casterArchetypeId"/>.</summary>
    public static bool TryGetRally(ushort casterArchetypeId, out MonsterRallySpec spec)
    {
        if (casterArchetypeId == s_deathKnightRally.CasterArchetypeId)
        {
            spec = s_deathKnightRally;
            return true;
        }

        spec = default;
        return false;
    }
}
