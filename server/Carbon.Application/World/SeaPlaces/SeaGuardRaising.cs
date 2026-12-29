// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy.Treasure;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Places;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>
/// Raises and takes away the guards of the wrecks and temples (ADR-211 D3). They are not the spawner's: they count for no
/// budget. Call under the world lock.
/// </summary>
internal sealed class SeaGuardRaising(
    WorldSimulation simulation,
    CreatureSystems creatures,
    MonsterCatalog catalog,
    IGameplayEntropy entropy,
    IWorldClock clock,
    float tileSize)
{
    private const ulong RollSalt = 0x5345414755415244UL; // "SEAGUARD"

    // Nearer than this, a guard is seen rising.
    private const float SeenTiles = 24f;

    /// <summary>Brings out whoever of the watch is left, setting a new watch when none is.</summary>
    public void Raise(SeaPlace place, SeaPlaceEntry settings, float nearestTiles)
    {
        ulong tick = clock.CurrentTick;
        DeterministicRandom random = entropy.KeyAt(tick).CreateRandom(
            GameplayDomain.Spawn, RollSalt ^ (ulong)TileKey.Pack(place.Site.TileX, place.Site.TileY), tick);
        if (place.Left == 0)
        {
            place.Left = random.NextInt(settings.MinGuards, settings.MaxGuards + 1);
            place.ChampionLeft = true;
        }

        int others = place.Left - (place.ChampionLeft ? 1 : 0);
        for (int i = 0; i < others; i++)
        {
            place.Guards.Add(this.Spawn(place, 1 + i, settings, MonsterRank.Normal, nearestTiles <= SeenTiles, ref random));
        }

        if (place.ChampionLeft)
        {
            place.Champion = this.Spawn(place, 0, settings, MonsterRank.Champion, nearestTiles <= SeenTiles, ref random);
        }
    }

    /// <summary>Takes away whoever is out.</summary>
    public void Withdraw(SeaPlace place)
    {
        for (int i = 0; i < place.Guards.Count; i++)
        {
            this.Despawn(place.Guards[i]);
        }

        this.Despawn(place.Champion);
        place.Guards.Clear();
        place.Champion = Entity.Null;
    }

    private void Despawn(Entity monster)
    {
        if (simulation.Entities.IsAlive(monster))
        {
            simulation.DespawnEntity(monster);
        }
    }

    private Entity Spawn(
        SeaPlace place, int post, SeaPlaceEntry settings, MonsterRank rank, bool isSeen, ref DeterministicRandom random)
    {
        (int dx, int dy) = SeaPlacePlan.Post(post);
        Vector2 position = place.Centre + (new Vector2(dx, dy) * tileSize);
        string species = settings.Guards[random.NextInt(0, settings.Guards.Count)];
        if (!catalog.TryGetIndex(species, out ushort index))
        {
            throw new InvalidOperationException($"treasure.json names an unknown sea guard '{species}'.");
        }

        MonsterDefinition definition = catalog.GetDefinition(index);
        ScaledMonsterStats stats = creatures.Spawner.Scaling.Compute(
            creatures.Spawner.OriginDistance(position), creatures.Spawner.IsNight, definition);
        byte affixes = MonsterRankPolicy.RollAffixes(creatures.Spawner.Ranks, rank, ref random);
        ScaledMonsterStats ranked = MonsterRankPolicy.ApplyRank(creatures.Spawner.Ranks, in stats, rank);
        ScaledMonsterStats rolled = MonsterRankPolicy.ApplyAffixes(creatures.Spawner.Ranks, in ranked, affixes);
        ScaledMonsterStats final = rolled with
        {
            MaxHealth = rolled.MaxHealth * settings.HealthShare,
            Damage = rolled.Damage * settings.DamageShare,
        };
        MonsterBirth birth = new(index, position, final, WorldLayers.Monster, WorldLayers.Player)
        {
            Rank = rank,
            AffixMask = affixes,
            Traits = MonsterTraits.Summoned,
            IsSeen = isSeen,
        };
        Entity monster = MonsterFactory.Spawn(simulation, catalog, in birth);
        ref AiBrainComponent brain = ref simulation.Entities.GetComponent<AiBrainComponent>(monster);
        brain = brain with { AggroRadius = settings.AggroTiles * tileSize, LeashRadius = settings.LeashTiles * tileSize, PatrolRadius = 2f * tileSize };
        return monster;
    }
}
