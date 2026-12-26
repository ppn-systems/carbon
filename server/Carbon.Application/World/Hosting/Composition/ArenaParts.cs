// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Parties;
using Carbon.Application.World.War;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the arena worlds, the war and what a kill gives of one world.</summary>
internal sealed class ArenaParts
{
    public ArenaParts(WorldBlueprint built)
    {

        this.Arenas = new Arenas.ArenaGrounds(
            built.Ground.ActorsByNetworkId, built.Ground.Simulation, built.Creature.Creatures, built.Creature.CreatureCatalog, built.Dependencies.TileSize, WorldLayers.Monster, WorldLayers.Player, built.Defence.MonsterBirths);
        this.Tower = new TowerParts(built, this.Arenas);
        this.Rift = new RiftParts(built, this.Arenas);
        this.Warfield = new War.WarfieldService(
            built.Gate,
            new War.WarGround(built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Hand.Protection, built.Ground.Outbound, new War.WarTicks(built.Ground.Clock, built.Dependencies.TickRate), built.Dependencies.TileSize),
            built.Character.PlayerDeeds, built.Ground.Time, built.Ground.Logger, built.Ground.Notices, built.Ground.ShutdownDoors);
        this.WarReadiness = new War.WarReadiness(built.Gate, built.Ground.Players, built.Character.TradeTable, built.Field.GuildVault, built.Character.SaveHolds, built.Defence.RaidDefenders);
        this.PartyNearby = new Parties.PartyNearby(built.Ground.Players, built.Ground.Simulation, built.Ground.PartyShare, built.Dependencies.TileSize);
        this.PartyRewards = new Parties.PartyRewards(built.Character.ProgressionService, built.Character.Power);
        this.PartyVitals = new Parties.PartyVitals(built.Gate, built.Ground.Players, built.Ground.Simulation, built.Dependencies.WorldId);

        this.LootPickup = new GroundLootPickupService(
            built.Ground.Simulation,
            built.Creature.LyingLoot,
            built.Creature.Walkover,
            built.Ground.Clock,
            built.Hand.Reach.HasClearLine,
            new BagPickup(
                built.Ground.Tables, built.Creature.LyingLoot, built.Ground.BagReplicator, built.Character.Changes,
                state => built.Character.BagLocks.IsBagLocked(state.Session.ConnectionId), built.Character.Codex.RecordItemDiscoveredLocked),
            new WalletPickup(
                built.Creature.LyingLoot, built.Ground.BagReplicator, built.Ground.Clock, built.Character.Changes,
                new Parties.PartyGold(this.PartyNearby, built.Character.Changes, built.Ground.BagReplicator, built.Ground.Clock)));
        this.LivingMonsters = new(built.Ground.Simulation);
    }

    internal ArenaGrounds Arenas { get; }

    internal Pets.LivingMonsters LivingMonsters { get; }

    internal GroundLootPickupService LootPickup { get; }

    internal PartyNearby PartyNearby { get; }

    internal PartyRewards PartyRewards { get; }

    internal PartyVitals PartyVitals { get; }

    internal RiftParts Rift { get; }

    internal TowerParts Tower { get; }

    internal WarReadiness WarReadiness { get; }

    internal WarfieldService Warfield { get; }
}
