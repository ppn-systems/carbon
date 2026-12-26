// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Props;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.StatusEffects;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Hosting;

/// <summary>Switches a running world to the tables of a new config snapshot (ADR-014 hot reload).</summary>
internal sealed class WorldReload(
    WorldTables tables,
    EnchantStrikeHooks enchantHooks,
    IReadOnlyDictionary<string, ushort> archetypeByMonsterId,
    NeedsService needs,
    PlayerRegistry players,
    CharacterProgressionService progression,
    StatusEffectService statusEffects,
    MonsterHitStatuses monsterHits,
    StaminaService stamina,
    ChunkWorld2D chunkWorld,
    PropRegrowthService propRegrowth,
    CodexCatalogMetadata codex,
    MonsterCatalog monsters)
{
    /// <summary>
    /// Applies the snapshot in this order; a part that is <see langword="null"/> stays as it is, but for the economy,
    /// whose absence keeps the item rules. Meals in progress move to the new food catalog. Players keep their needs
    /// values and wallet caps. Call under the world lock.
    /// </summary>
    public void ApplyLocked(WorldCatalogSnapshot snapshot)
    {
        if (snapshot.Skills is not null)
        {
            tables.SwapSkills(snapshot.Skills);
        }

        tables.SwapEconomy(snapshot.Economy);
        enchantHooks.Configure(tables.ItemRules, archetypeByMonsterId);
        needs.Reconfigure(snapshot.NeedsConfig, snapshot.FoodCatalog);
        if (snapshot.Races is { } races)
        {
            tables.SwapRaces(races);
            foreach (PlayerState player in players.Values)
            {
                player.RaceModifiers = races.GetStatModifiers(player.SourceCharacter.Look);
                progression.RecomputeDerivedStats(player);
                player.IsStatsDirty = true;
            }
        }

        progression.Reconfigure(snapshot.Progression, players.Values);
        if (snapshot.StatusEffects is not null)
        {
            statusEffects.Reconfigure(snapshot.StatusEffects);
            monsterHits.RebuildProcTable();
        }

        if (snapshot.Stamina is not null)
        {
            stamina.Reconfigure(snapshot.Stamina);
        }

        if (snapshot.Water is not null)
        {
            chunkWorld.Water.Rules = snapshot.Water;
        }

        if (snapshot.PropRegrowth is not null)
        {
            propRegrowth.Rules = snapshot.PropRegrowth;
        }

        if (snapshot.PropHarvest is not null)
        {
            tables.SwapPropHarvest(snapshot.PropHarvest);
        }

        codex.Rebuild(monsters, tables.Economy);
    }
}
