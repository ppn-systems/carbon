// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Creatures.Definitions;

namespace Carbon.Application.World.Monsters;

/// <summary>The two ways between a monster id of the catalog and its archetype number.</summary>
internal static class ArchetypeMaps
{
    public static FrozenDictionary<ushort, string> IdByArchetype(MonsterCatalog catalog)
    {
        ReadOnlySpan<MonsterDefinition> defs = catalog.Definitions;
        if (defs.IsEmpty)
        {
            return FrozenDictionary<ushort, string>.Empty;
        }

        Dictionary<ushort, string> map = new(defs.Length);
        for (int i = 0; i < defs.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(defs[i].Id))
            {
                _ = map.TryAdd(defs[i].ArchetypeId, defs[i].Id);
            }
        }

        return map.Count == 0 ? FrozenDictionary<ushort, string>.Empty : map.ToFrozenDictionary();
    }

    public static Dictionary<string, ushort> ArchetypeById(MonsterCatalog catalog)
    {
        Dictionary<string, ushort> map = new(StringComparer.Ordinal);
        foreach (MonsterDefinition def in catalog.Definitions)
        {
            map[def.Id] = def.ArchetypeId;
        }

        return map;
    }

    /// <summary>The archetype of the actor with a network id; 0 when there is none.</summary>
    public static ushort OfActor(Dictionary<ulong, NpcActorProfile> actors, ulong networkId) =>
        actors.TryGetValue(networkId, out NpcActorProfile actor) ? actor.ArchetypeId : (ushort)0;
}
