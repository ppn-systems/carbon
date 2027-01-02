// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using Carbon.Application.World.Construction.Permissions;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Monsters;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common.Worlds;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Items.Systems;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the creatures of one world, what they drop, and who may build there.</summary>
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
        else if (built.Ground.Traits.IsDeep)
        {
            this.CreatureContent = this.CreatureContent with { Spawning = this.CreatureContent.Spawning.ForUnderworld() };
        }
        else if (built.Dependencies.WorldKind == WorldKind.Dungeon)
        {
            this.CreatureContent = this.CreatureContent with { Spawning = this.CreatureContent.Spawning.ForDungeon() };
        }
        this.CreatureCatalog = this.CreatureContent.Catalog;
        this.MonsterIdByArchetype = ArchetypeMaps.IdByArchetype(this.CreatureCatalog);
        this.LateStrikes = new();
        this.LateStatuses = new();
        this.Creatures = CreatureRegistration.Register(
            built.Ground.Simulation,
            this.CreatureContent,
            built.Ground.ChunkWorld,
            built.Ground.Entropy,
            built.Dependencies.TileSize,
            new Combat.Damage.MonsterAttackEffects(built.Ground.ChunkWorld.Physics, this.LateStrikes),
            () => this.LateStatuses.Value.Catalog);
        this.Creatures.Ai.GetDetectionScale = built.Ground.Rain.DetectionScaleAt;
        built.Ground.Simulation.RegisterSystem(new LootExpirationSystem());
        this.Aggro = new MonsterAggro(built.Ground.Simulation, WorldLayers.Monster);
        this.LateReplication = new();
        void StackChanged(ulong lootNetId) => this.LateReplication.Value.QueueSpawnRefresh(lootNetId);
        this.LyingLoot = new GroundLootBook(built.Ground.Simulation, built.Ground.Clock, StackChanged);
        this.Walkover = new(this.LyingLoot, built.Ground.Clock);
        this.GroundLoot = new GroundLootService(built.Ground.Simulation, built.Ground.Tables, built.Ground.Ids, built.Ground.Clock, this.LyingLoot, this.Walkover, built.Ground.ChunkWorld);
        this.Permissions = new BuildPermissionBook(built.Ground.BuildRights);
    }

    internal MonsterAggro Aggro { get; }

    internal GroundLootBook LyingLoot { get; }

    internal GroundLootWalkover Walkover { get; }

    internal MonsterCatalog CreatureCatalog { get; }

    internal CreatureContent CreatureContent { get; }

    internal CreatureSystems Creatures { get; }

    internal GroundLootService GroundLoot { get; }

    internal Core.Late<Combat.Damage.MonsterStrikes> LateStrikes { get; }

    internal Core.Late<AoiReplicator> LateReplication { get; }

    internal Core.Late<StatusEffectService> LateStatuses { get; }

    internal FrozenDictionary<ushort, string> MonsterIdByArchetype { get; }

    internal BuildPermissionBook Permissions { get; }
}
