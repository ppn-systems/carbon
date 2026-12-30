// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using System.Collections.Generic;

namespace Carbon.Application.World.Outposts;

/// <summary>
/// Raises and takes away the garrisons (ADR-205 D4). Its monsters are not the spawner's: they count for no budget. Call
/// under the world lock.
/// </summary>
internal sealed class OutpostRaising(
    WorldSimulation simulation,
    CreatureSystems creatures,
    MonsterCatalog catalog,
    GameplayEntropy entropy,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    OutpostDocument settings,
    float tileSize)
{
    private const ulong RollSalt = 0x4F5554504F535453UL;
    private const float FleeTiles = 16f;

    /// <summary>Rolls how many guards a place has beside its leader.</summary>
    public int RollSize(in OutpostSite site, ulong tick) =>
        RandomFor(entropy, in site, tick).NextInt(settings.MinGuards, settings.MaxGuards + 1);

    /// <summary>Brings the garrison out on its posts.</summary>
    public void Raise(OutpostPlace place, ulong tick, bool isSeen)
    {
        OutpostSite site = place.Site;
        OutpostLayout layout = OutpostLayouts.Of(in site);
        OutpostKindDocument holders = settings.Of(site.Kind);
        DeterministicRandom random = RandomFor(entropy, in site, tick);
        ReadOnlySpan<OutpostSpot> posts = layout.Guards;
        for (int i = 0; i < place.State.GuardsLeft; i++)
        {
            string species = holders.Guards[random.NextInt(0, holders.Guards.Count)];
            OutpostSpot post = posts[i % posts.Length];
            place.Guards.Add(this.Spawn(place, in post, species, MonsterRank.Normal, isSeen, ref random));
        }

        if (place.State.Status == OutpostStatus.Held)
        {
            OutpostSpot post = layout.Leader;
            place.Leader = this.Spawn(place, in post, holders.Leader, MonsterRank.Champion, isSeen, ref random);
            place.LeaderIsUnnamed = true;
        }
    }

    /// <summary>Turns whoever is left to run from the banner, without a fight (D6).</summary>
    public void Scatter(OutpostPlace place)
    {
        for (int i = 0; i < place.Guards.Count; i++)
        {
            Entity guard = place.Guards[i];
            if (!simulation.Entities.IsAlive(guard) || !simulation.Entities.HasTransform(guard))
            {
                continue;
            }

            Vector2 position = simulation.Entities.GetTransform(guard).Position;
            Vector2 away = position - place.Centre;
            Vector2 direction = away.LengthSquared() > 1f ? Vector2.Normalize(away) : Vector2.UnitY;
            EnemyLoss.ForgetAll(simulation.Entities, guard);
            ref AiBrainComponent brain = ref simulation.Entities.GetComponent<AiBrainComponent>(guard);
            Vector2 refuge = position + (direction * FleeTiles * tileSize);
            brain = brain.MarchingTo(refuge, FleeTiles * tileSize) with { TargetEntity = default, AggroRadius = 0f };
        }
    }

    /// <summary>Takes away whoever of the garrison is left.</summary>
    public void Withdraw(OutpostPlace place)
    {
        for (int i = 0; i < place.Guards.Count; i++)
        {
            this.Despawn(place.Guards[i]);
        }

        this.Despawn(place.Leader);
        place.Guards.Clear();
        place.Leader = Entity.Null;
        place.LeaderIsUnnamed = false;
    }

    /// <summary>Gives the leader the name of its kind, once it has its network number (the tick it came out).</summary>
    public void Name(OutpostPlace place)
    {
        if (!place.LeaderIsUnnamed || !simulation.Entities.IsAlive(place.Leader) ||
            !simulation.TryGetNetworkIdentity(place.Leader, out NetworkIdentity identity) ||
            !actorsByNetworkId.TryGetValue(identity.NetworkId, out NpcActorProfile profile))
        {
            return;
        }

        actorsByNetworkId[identity.NetworkId] = profile with { Name = LeaderKey(place.Site.Kind) };
        place.LeaderIsUnnamed = false;
    }

    private static string LeaderKey(OutpostKind kind) => kind switch
    {
        OutpostKind.GnollCamp => "outpost.gnoll_camp.leader",
        OutpostKind.BrokenWatchtower => "outpost.broken_watchtower.leader",
        OutpostKind.AshenAltar => "outpost.ashen_altar.leader",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of outpost."),
    };

    private void Despawn(Entity monster)
    {
        if (simulation.Entities.IsAlive(monster))
        {
            simulation.DespawnEntity(monster);
        }
    }

    private Entity Spawn(
        OutpostPlace place, in OutpostSpot post, string species, MonsterRank rank, bool isSeen, ref DeterministicRandom random)
    {
        (int dx, int dy) = OutpostLayout.Orient(post.X, post.Y, place.Site.Orientation);
        Vector2 position = place.Centre + (new Vector2(dx, dy) * tileSize);
        if (!catalog.TryGetIndex(species, out ushort index))
        {
            throw new InvalidOperationException($"outposts.json names an unknown species '{species}'.");
        }

        MonsterDefinition definition = catalog.GetDefinition(index);
        ScaledMonsterStats stats = creatures.Spawner.Scaling.Compute(
            creatures.Spawner.OriginDistance(position), creatures.Spawner.IsNight, definition);
        byte affixes = MonsterRankPolicy.RollAffixes(creatures.Spawner.Ranks, rank, ref random);
        ScaledMonsterStats ranked = MonsterRankPolicy.ApplyRank(creatures.Spawner.Ranks, in stats, rank);
        ScaledMonsterStats final = MonsterRankPolicy.ApplyAffixes(creatures.Spawner.Ranks, in ranked, affixes);
        MonsterBirth birth = new(index, position, final, WorldLayers.Monster, WorldLayers.Player)
        {
            Rank = rank,
            AffixMask = affixes,
            Traits = MonsterTraits.Summoned,
            IsSeen = isSeen,
        };
        Entity monster = MonsterFactory.Spawn(simulation, catalog, in birth);
        ref AiBrainComponent brain = ref simulation.Entities.GetComponent<AiBrainComponent>(monster);
        brain = brain with { LeashRadius = settings.LeashTiles * tileSize, PatrolRadius = settings.PatrolTiles * tileSize };
        return monster;
    }

    private static DeterministicRandom RandomFor(IGameplayEntropy source, in OutpostSite site, ulong tick) => source.KeyAt(tick).CreateRandom(
        GameplayDomain.Spawn, RollSalt ^ (ulong)Carbon.Maps.Data.TileKey.Pack(site.TileX, site.TileY), tick);
}
