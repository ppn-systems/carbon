// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.Systems;
using Carbon.Application.World.Core;
using Carbon.Combat.Attacks;
using Carbon.Creatures;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>Registers the creature systems of a world: where monsters are born and how they think and attack (ADR-013).</summary>
internal static class CreatureRegistration
{
    /// <summary>
    /// Registers the creature systems that spawn monsters and run their attacks, on <see cref="WorldLayers.Monster"/> against
    /// <see cref="WorldLayers.Player"/>.
    /// </summary>
    public static CreatureSystems Register(
        WorldSimulation simulation,
        CreatureContent content,
        ChunkWorld2D chunkWorld,
        IGameplayEntropy entropy,
        float tileSize,
        IAttackEffects effects,
        Func<Carbon.Combat.Statuses.Config.StatusEffectCatalog> statusCatalogProvider)
    {
        if (content.Spawning.MonsterLayer != WorldLayers.Monster || content.Spawning.TargetLayerMask != WorldLayers.Player)
        {
            throw new ArgumentException(
                $"spawning.json monsterLayer/targetLayerMask must be {WorldLayers.Monster}/{WorldLayers.Player} "
                + "to match the server collision layers.",
                nameof(content));
        }

        SpawnGround ground = new(
            new HiddenChamberSpawnSurface(
                chunkWorld,
                new ChunkWorldSpawnSurface(
                    chunkWorld,
                    content.Spawning.VillageSafeMarginTiles,
                    content.Spawning.Dungeon?.ExitSafeMarginTiles ?? 8)),
            chunkWorld.SpawnWorldPosition);
        CreatureHooks hooks = new(
            effects,
            body => new AiBehaviorSystem(body, chunkWorld.NavGrid, tileSize, WorldLayers.Monster),
            statusCatalogProvider);
        LairSources lairSources = new(
            content.Spawning.BossLairs is { } lairs && chunkWorld.Generator is not Maps.Caverns.ICavernPocketSites
                ? new ChunkWorldLairSource(chunkWorld, lairs.LairChance)
                : null,
            Land: lairCfg => new LandBossLairSource(chunkWorld, lairCfg),
            Cavern: chunkWorld.Generator is Carbon.Maps.Caverns.ICavernPocketSites sites
                ? new CavernBossLairSource(sites, tileSize)
                : null,
            Underworld: chunkWorld.Generator is Carbon.Maps.Generators.UnderworldWorldGenerator underworld
                ? new UnderworldBossLairSource(chunkWorld, underworld.Lairs)
                : null);

        return CreatureSystems.Register(simulation, content.Catalog, content.Spawning, in ground, entropy, in hooks, in lairSources);
    }
}
