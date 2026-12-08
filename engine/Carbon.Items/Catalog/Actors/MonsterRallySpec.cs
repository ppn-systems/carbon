// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Catalog.Actors;

/// <summary>
/// Data-driven specification for a monster's unholy/pack rally utility effect.
/// </summary>
public readonly record struct MonsterRallySpec(
    ushort CasterArchetypeId,
    float RadiusPx,
    float HealMaxHealthRatio,
    string StatusEffectKey,
    byte StatusLevel,
    ushort[] EligibleAllyArchetypeIds)
{
    /// <summary>Gets whether <paramref name="allyArchetypeId"/> receives this rally effect.</summary>
    public bool IncludesAlly(ushort allyArchetypeId)
    {
        for (int i = 0; i < this.EligibleAllyArchetypeIds.Length; i++)
        {
            if (this.EligibleAllyArchetypeIds[i] == allyArchetypeId)
            {
                return true;
            }
        }

        return false;
    }
}
