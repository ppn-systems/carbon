// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.World.Ports;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Codex.Bestiary;

/// <summary>Which species the bestiary shows and which of them is chosen. Reading it changes no state.</summary>
internal sealed class CodexBestiary
{
    private readonly List<MonsterDefinition> _species = new(64);

    public IReadOnlyList<MonsterDefinition> Species => _species;

    public void Filter(IWorldCombatView combat, CodexBestiaryFilter filter)
    {
        _species.Clear();
        ReadOnlySpan<MonsterDefinition> all = combat.Monsters.Current.Definitions;
        for (int i = 0; i < all.Length; i++)
        {
            if (Matches(all[i], filter))
            {
                _species.Add(all[i]);
            }
        }
    }

    /// <summary>The species of <paramref name="archetypeId"/>, else the first shown.</summary>
    public MonsterDefinition? Chosen(ushort archetypeId)
    {
        for (int i = 0; i < _species.Count; i++)
        {
            if (_species[i].ArchetypeId == archetypeId)
            {
                return _species[i];
            }
        }

        return _species.Count > 0 ? _species[0] : null;
    }

    // A species lives where its table lists it, so one that lives both under and above ground shows under both.
    private static bool Matches(MonsterDefinition monster, CodexBestiaryFilter filter)
    {
        bool cavern = false;
        bool surface = false;
        for (int b = 0; b < monster.PreferredBiomes.Count; b++)
        {
            cavern |= BiomeLand.IsUnderground(monster.PreferredBiomes[b]);
            surface |= !BiomeLand.IsUnderground(monster.PreferredBiomes[b]);
        }

        return filter switch
        {
            CodexBestiaryFilter.Overworld => surface,
            CodexBestiaryFilter.Cavern => cavern,
            CodexBestiaryFilter.Bosses => monster.IsBoss,
            CodexBestiaryFilter.All or _ => true,
        };
    }
}
