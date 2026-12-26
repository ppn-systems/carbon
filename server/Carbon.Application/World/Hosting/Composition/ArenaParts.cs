// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Application.World.War;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the arena worlds, the war and what a kill gives of one world.</summary>
internal sealed class ArenaParts
{
    public ArenaParts(WorldBlueprint built)
    {

        this.Arenas = new Arenas.ArenaGrounds(
            built.Ground.ActorsByNetworkId, built.Ground.Simulation, built.Creature.Creatures, built.Creature.CreatureCatalog, built.Dependencies.TileSize, WorldLayers.Monster, WorldLayers.Player, built.Defence.MonsterSpawns);
        this.Tower = new Tower.TowerService(
            built.Gate, built.Ground.Players, built.Ground.LivingPlayers, built.Ground.Simulation, built.Ground.NpcReach, built.Ground.ActorsByNetworkId, built.Character.StatusEffects, built.Ground.Tables, built.Ground.Entropy, built.Ground.Outbound, built.Ground.RewardDelivery,
            built.Ground.Time, built.Ground.Logger, built.Dependencies.TowerStore, built.Character.TowerBests, built.Ground.Traits.IsTower, built.Dependencies.TileSize, built.Dependencies.TickRate, this.Arenas, built.Ground.Clock, built.Character.Changes, built.Character.BagLocks, built.Character.PlayerDeeds);
        this.RiftPayouts = built.Ground.Shared.RiftPayouts;
        this.Rift = new Rift.RiftService(
            built.Gate, built.Ground.Players, built.Ground.LivingPlayers, built.Ground.Simulation, built.Ground.NpcReach, built.Ground.ActorsByNetworkId, built.Character.StatusEffects, built.Ground.Tables, built.Ground.Entropy, built.Ground.Outbound, built.Ground.RewardDelivery, built.Ground.Time, built.Ground.Logger,
            built.Character.RiftLedger, built.Ground.PartyShare, built.Ground.Traits.IsRift, built.Dependencies.TileSize, built.Dependencies.TickRate, this.Arenas, built.Ground.Clock, built.Character.Changes, built.Character.BagLocks, built.Environment.Revival, built.Creature.Aggro, built.Character.Chat, this.RiftPayouts,
            new Rift.RiftItemRewards(built.Ground.Tables, built.Ground.RewardDelivery, built.Character.Changes, built.Character.BagLocks, built.Ground.Shared.SystemMail), built.Character.PlayerDeeds);
        this.Warfield = new War.WarfieldService(
            built.Gate,
            new War.WarGround(built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Hand.Protection, built.Ground.Outbound, new War.WarTicks(built.Ground.Clock, built.Dependencies.TickRate), built.Dependencies.TileSize),
            built.Character.PlayerDeeds, built.Ground.Time, built.Ground.Logger, built.Ground.Notices, built.Ground.ShutdownDoors);
        this.WarReadiness = new War.WarReadiness(built.Gate, built.Ground.Players, built.Character.TradeTable, built.Field.GuildVault, built.Character.Persistence, built.Defence.RaidDefenders);
        this.PartyRewards = new Parties.PartyRewards(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.BagReplicator, built.Ground.PartyShare, built.Character.ProgressionService, built.Dependencies.WorldId, built.Dependencies.TileSize, built.Ground.Clock, built.Character.Changes, built.Character.Power);

        this.LootPickup = new GroundLootPickupService(
            built.Ground.Simulation,
            built.Creature.LyingLoot,
            built.Creature.Walkover,
            built.Ground.Clock,
            built.Hand.Reach.HasClearLine,
            new BagPickup(
                built.Ground.Tables, built.Creature.LyingLoot, built.Ground.BagReplicator, built.Character.Changes,
                state => built.Character.BagLocks.IsBagLocked(state.Session.ConnectionId), built.Character.Codex.RecordItemDiscoveredLocked),
            new WalletPickup(built.Creature.LyingLoot, built.Ground.BagReplicator, built.Ground.Clock, built.Character.Changes, this.PartyRewards.ShareGoldLocked));
        this.LivingMonsters = new(built.Ground.Simulation);
    }

    internal ArenaGrounds Arenas { get; }

    internal Pets.LivingMonsters LivingMonsters { get; }

    internal GroundLootPickupService LootPickup { get; }

    internal PartyRewards PartyRewards { get; }

    internal RiftService Rift { get; }

    internal Rift.RiftPayouts RiftPayouts { get; }

    internal TowerService Tower { get; }

    internal WarReadiness WarReadiness { get; }

    internal WarfieldService Warfield { get; }
}
