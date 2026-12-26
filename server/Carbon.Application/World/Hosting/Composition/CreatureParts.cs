// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Combat;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Creatures.Definitions;
using Carbon.Creatures;
using Carbon.Items.Systems;
using System.Collections.Frozen;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the creatures of one world, what they drop, and what is built on its ground.</summary>
internal sealed class CreatureParts
{
    public CreatureParts(WorldBlueprint built)
    {
        this.CreatureContent = built.Dependencies.Creatures;
        if (built.Ground.Traits.IsTown)
        {
            // Never mutate shared dependencies.Creatures.Spawning — clone with an unbounded safe zone for TownHub.
            this.CreatureContent = this.CreatureContent with { Spawning = this.CreatureContent.Spawning.WithSafeZoneRadius(1_000_000f) };
        }
        else if (built.Ground.Traits.IsArena)
        {
            this.CreatureContent = this.CreatureContent with { Spawning = this.CreatureContent.Spawning.ForArena() };
        }
        else if (built.Dependencies.WorldKind == WorldKind.Dungeon)
        {
            this.CreatureContent = this.CreatureContent with { Spawning = this.CreatureContent.Spawning.ForDungeon() };
        }
        this.CreatureCatalog = this.CreatureContent.Catalog;
        this.MonsterIdByArchetype = Monsters.ArchetypeMaps.IdByArchetype(this.CreatureCatalog);
        this.LateDamage = new();
        this.LateStatuses = new();
        this.Creatures = Monsters.MonsterSpawnService.Register(built.Ground.Simulation, this.CreatureContent, built.Ground.ChunkWorld, built.Ground.Entropy, built.Dependencies.TileSize, WorldLayers.Monster, WorldLayers.Player, new Combat.MonsterAttackEffects(built.Ground.ChunkWorld, this.LateDamage, built.Dependencies.TileSize), () => this.LateStatuses.Value.Catalog);
        built.Ground.Simulation.RegisterSystem(new LootExpirationSystem());
        this.Aggro = new MonsterAggro(built.Ground.Simulation, WorldLayers.Monster);
        this.LateReplication = new();
        void StackChanged(ulong lootNetId) => this.LateReplication.Value.QueueSpawnRefresh(lootNetId);
        this.LyingLoot = new GroundLootBook(built.Ground.Simulation, built.Ground.Clock, StackChanged);
        this.Walkover = new(this.LyingLoot, built.Ground.Clock);
        this.GroundLoot = new GroundLootService(built.Ground.Simulation, built.Ground.Tables, built.Ground.Ids, built.Ground.Clock, this.LyingLoot, this.Walkover);
        this.Construction = new ConstructionService(
            built.Ground.ChunkWorld,
            built.Dependencies.StructureCatalog,
            built.Ground.Occupancy.IsLivingEntityOnTile,
            built.Ground.Simulation,
            built.Dependencies.TileSize,
            built.Ground.Tables,
            built.Ground.Outbound,
            built.Ground.Flusher.DirtyChunks,
            built.Ground.Area.AppendTileRecipients,
            (pos, item) => this.GroundLoot.Spawn(pos, in item),
            built.Ground.BuildRights.Table);
        this.Permissions = new BuildPermissionBook(built.Ground.BuildRights);
        this.Doors = new DoorService(built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, this.Construction, this.LyingLoot, built.Ground.Flusher, built.Ground.Occupancy.IsFriendlyEntityOnTile, built.Ground.Occupancy.IsHostileNearDoor, built.Dependencies.TileSize);
    }

    internal MonsterAggro Aggro { get; }

    internal ConstructionService Construction { get; }

    internal GroundLootBook LyingLoot { get; }

    internal GroundLootWalkover Walkover { get; }

    internal MonsterCatalog CreatureCatalog { get; }

    internal CreatureContent CreatureContent { get; }

    internal CreatureSystems Creatures { get; }

    internal DoorService Doors { get; }

    internal GroundLootService GroundLoot { get; }

    internal Hosting.Late<Combat.PlayerDamageService> LateDamage { get; }

    internal Hosting.Late<AoiReplicator> LateReplication { get; }

    internal Hosting.Late<StatusEffectService> LateStatuses { get; }

    internal FrozenDictionary<ushort, string> MonsterIdByArchetype { get; }

    internal BuildPermissionBook Permissions { get; }
}
