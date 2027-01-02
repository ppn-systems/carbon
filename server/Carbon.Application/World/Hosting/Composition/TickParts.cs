// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actions;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Lava;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Steps;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes what only the tick runs of one world.</summary>
internal sealed class TickParts
{
    public TickParts(WorldBlueprint built)
    {
        this.Bounds = new(built.Ground.Players, built.Ground.Simulation, built.Dependencies.TileSize);
        this.LunarEvents = new(
            built.Ground.Environment, built.Ground.Clock, built.Dependencies.TickRate, built.Dependencies.WorldKind == WorldKind.Overworld, built.Creature.Creatures, built.Ground.Entropy,
            built.Ground.EnvironmentBroadcast);
        this.PlayerAttacks = new(built.Ground.Players, built.Character.StatusEffects, built.Action.Actions);
        this.RiftPayoutStep = new(built.Ground.Traits, built.Arena.Rift.Payouts, built.Ground.Players, built.Character.BagLocks, built.Character.Changes, built.Character.Chat, built.Ground.RewardDelivery);
        this.ArenaDispatch = new(built.Arena.WayHome, built.Ground.Shared.TowerLedger, built.Arena.Rift.Saves, built.Ground.Logger);
        this.Despawns = new(built.Ground.Simulation, built.Creature.LyingLoot, built.Ground.ActorsByNetworkId, built.Hand.Projectiles);
        this.MonsterWatch = new(built.Creature.Creatures, built.Settlement.Replication, built.Dependencies.TileSize, built.Ground.Players, built.Ground.Simulation);
        HealthRegeneration regeneration = new(built.Ground.Simulation, built.Ground.Clock, built.Dependencies.TickRate, built.Character.Needs, built.Character.StatusEffects, built.Character.NeedsStatuses);
        this.Upkeep = new(
            built.Ground.Players, built.Ground.Simulation,
            new PlayerExploration(built.Ground.Traits, built.Ground.ChunkWorld, built.Character.Codex, built.Character.QuestGoals, built.Settlement.Population, built.Dependencies.TileSize),
            regeneration, built.Arena.LootPickup,
            new Progression.SkillTrainingPulse(built.Character.SkillTraining, built.Ground.Time, built.Ground.Clock, built.Dependencies.TickRate),
            built.Hand.Gear);
        this.Observation = new(
            built.Ground.Players, built.Ground.Simulation,
            new PlayerReport(built.Ground.Clock, built.Settlement.Replication, built.Character.Updates, built.Conflict.OwnerStatuses, built.Hand.Oxygen, built.Hand.Stamina));
        CavernHazardStep cavernHazards = new(
            built.Ground.Traits, built.Ground.Clock, built.Dependencies.TileSize, built.Ground.ChunkWorld, built.Ground.Simulation,
            new CavernHazardStrike(built.Defence.Duels, built.Ground.Simulation, built.Environment.Interruption, built.Character.StatusEffects, built.Character.CombatAnnouncer, built.Conflict.Death, built.Ground.Clock),
            new MineStrength(built.Ground.ChunkWorld));
        LavaBurn lava = new(
            new LavaGround(built.Ground.Traits, built.Ground.Clock, built.Dependencies.TickRate, built.Ground.ChunkWorld),
            built.Ground.Simulation,
            new LavaStrike(
                built.Defence.Duels, built.Environment.Interruption, built.Character.StatusEffects, built.Character.CombatAnnouncer,
                built.Conflict.Death));
        this.Pickups = new(built.Arena.LootPickup, built.Hand.Acts, built.Ground.Simulation, built.Gate, built.Ground.Players);
        this.Preparation = new(
            built.Ground.Players, built.Hand.Protection, built.Hand.Gear,
            new PlayerMovementStep(built.Ground.Simulation, built.Character.StatusEffects, built.Environment.Rest, built.Hand.Boats, built.Hand.Mounts, built.Hand.Stamina, built.Character.Needs),
            new PlayerRecovery(
                built.Command.Mending, built.Ground.Simulation,
                new Needs.NeedsActivityReport(built.Ground.Simulation, built.Character.Needs, built.Ground.Clock, built.Dependencies.TickRate),
                built.Character.StatusEffects,
                new Needs.RoomComfort(built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.StructureCatalog, built.Character.Needs, built.Dependencies.TileSize),
                built.Environment.Meals),
            new GroundHazards(cavernHazards, lava), this.Pickups);
        if (built.Ground.Traits.IsDeep &&
            built.Creature.CreatureContent.Spawning.Underworld is { Monsters: true, Stalker: { MonsterId.Length: > 0 } stalker } &&
            built.Creature.CreatureCatalog.TryGetIndex(stalker.MonsterId, out _))
        {
            this.Stalking = new(
                new Monsters.Stalking.StalkServices(
                    built.Ground.Simulation, built.Ground.Players, built.Creature.Creatures, built.Creature.CreatureCatalog,
                    built.Character.StatusEffects, built.Ground.Tables.ItemRules.Items),
                new Monsters.Stalking.StalkSetting(
                    built.Ground.Entropy, built.Ground.Clock, built.Ground.ChunkWorld, stalker, built.Dependencies.TileSize, built.Dependencies.TickRate));
        }
    }

    internal ArenaDispatch ArenaDispatch { get; }

    internal WorldBounds Bounds { get; }

    internal Monsters.Stalking.StalkingStep? Stalking { get; }

    internal DespawnStep Despawns { get; }

    internal Weather.LunarEventStep LunarEvents { get; }

    internal Monsters.MonsterWatch MonsterWatch { get; }

    internal PlayerObservationStep Observation { get; }

    internal Loot.QueuedPickupStep Pickups { get; }

    internal PlayerAttackStep PlayerAttacks { get; }

    internal PlayerPreparationStep Preparation { get; }

    internal PlayerUpkeepStep Upkeep { get; }

    internal Rift.Rewards.RiftPayoutStep RiftPayoutStep { get; }
}
