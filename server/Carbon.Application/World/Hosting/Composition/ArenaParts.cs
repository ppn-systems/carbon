// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Parties;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Diplomacy;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the arena worlds, the war and what a kill gives of one world.</summary>
internal sealed class ArenaParts
{
    public ArenaParts(WorldBlueprint built)
    {
        this.WayHome = new ArenaWayHome();
        this.Monsters = new ArenaMonsters(
            built.Ground.ActorsByNetworkId, built.Ground.Simulation, built.Creature.Creatures, built.Creature.CreatureCatalog, built.Dependencies.TileSize, WorldLayers.Monster, WorldLayers.Player);
        this.Tower = new TowerParts(built, this.Monsters, this.WayHome);
        this.Rift = new RiftParts(built, this.Monsters, this.WayHome);
        this.Warfield = new War.Arena.WarfieldService(
            built.Gate,
            new War.Arena.WarGround(built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Hand.Protection, built.Ground.Outbound, new WorldTicks(built.Ground.Clock, built.Dependencies.TickRate), built.Dependencies.TileSize),
            built.Character.PlayerDeeds, built.Ground.Time, built.Ground.Logger, built.Ground.Notices, built.Ground.ShutdownDoors);
        this.WarReadiness = new War.Diplomacy.WarReadiness(built.Gate, built.Ground.Players, built.Character.BagLocks, built.Defence.RaidDefenders);
        this.PartyNearby = new Parties.PartyNearby(built.Ground.Players, built.Ground.Simulation, built.Ground.PartyShare, built.Dependencies.TileSize);
        this.PartyVitals = new Parties.PartyVitals(built.Gate, built.Ground.Players, built.Ground.Simulation, built.Dependencies.WorldId);

        this.LootPickup = new GroundLootPickupService(
            built.Ground.Simulation,
            built.Creature.LyingLoot,
            built.Creature.Walkover,
            built.Ground.Clock,
            built.Ground.ChunkWorld.Hand,
            new BagPickup(
                built.Ground.Tables, built.Creature.LyingLoot, built.Ground.BagReplicator, built.Character.Changes,
                state => built.Character.BagLocks.IsBagLocked(state.Session.ConnectionId), built.Character.Codex.RecordItemDiscoveredLocked),
            new WalletPickup(
                built.Creature.LyingLoot, built.Ground.BagReplicator, built.Ground.Clock, built.Character.Changes,
                new Parties.PartyGold(this.PartyNearby, built.Character.Changes, built.Ground.BagReplicator, built.Ground.Clock)));
        this.LivingMonsters = new(built.Ground.Simulation);
    }

    internal ArenaMonsters Monsters { get; }

    internal ArenaWayHome WayHome { get; }

    internal Pets.Combat.LivingMonsters LivingMonsters { get; }

    internal GroundLootPickupService LootPickup { get; }

    internal PartyNearby PartyNearby { get; }

    internal PartyVitals PartyVitals { get; }

    internal RiftParts Rift { get; }

    internal TowerParts Tower { get; }

    internal WarReadiness WarReadiness { get; }

    internal WarfieldService Warfield { get; }
}
