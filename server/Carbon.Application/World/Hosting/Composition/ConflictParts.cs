// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Bouts;
using Carbon.Application.World.Death;
using Carbon.Application.World.StatusEffects;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes death, bouts and what a monster leaves of one world.</summary>
internal sealed class ConflictParts
{
    public ConflictParts(WorldBlueprint built)
    {

        Death.ArenaFallen arenaFallen = new(built.Arena.Tower.Fates, built.Arena.Rift.Fates);
        this.Death = new Death.PlayerDeathService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.Outbound, built.Ground.BagReplicator, built.Ground.Tables, built.Ground.ActorsByNetworkId, built.Character.StatusEffects, built.Character.SaveHolds,
            built.Character.Commerce, built.Character.ProgressionService, built.Defence.Duels, built.Ground.Traits.IsRift, built.Ground.Clock, built.Character.Changes, built.Environment.Rest, built.Creature.Aggro, built.Environment.Revival, built.Arena.Warfield, arenaFallen, built.Hand.Protection);

        this.Bouts = new Bouts.BoutService(
            built.Ground.Simulation, built.Character.Combat, built.Character.StatusEffects, built.Character.EnchantHooks, built.Character.ProgressionService, built.Defence.Duels, built.Ground.Clock, built.Character.Combat, built.Arena.Warfield, built.Environment.Interruption, built.Hand.Mounts);
        built.Defence.LateDuelBouts.Set(this.Bouts);
        Needs.EatenMeal eaten = new(
            built.Ground.Tables, built.Character.Codex, built.Hand.Consumables,
            new Needs.KitchenBonus(built.Ground.ChunkWorld, built.Ground.Simulation, built.Dependencies.TileSize),
            built.Ground.BagReplicator, built.Character.Changes);
        this.SurvivalEvents = new(
            built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Character.Needs, eaten,
            new Needs.Starvation(built.Ground.Simulation, built.Character.Changes, this.Death, this.Bouts, built.Character.Combat),
            built.Character.Changes);

        Combat.KillClaims claims = new(built.Environment.BossFight, built.Treasure.TreasureGuards);
        Combat.KillSpoils spoils = new(built.Treasure.MapSources, built.Settlement.Seasons);
        this.Rewards = new Combat.MonsterRewardService(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.ProgressionService, built.Character.Commerce, built.Ground.Environment, built.Creature.Creatures, built.Ground.Entropy, built.Ground.Tables, built.Ground.PartyShare,
            built.Settlement.BountyKills, built.Character.Codex, built.Ground.LifecycleEvents, () => built.Ground.Shared.LifecycleObserver.OrNull is not null, built.Creature.MonsterIdByArchetype, built.Ground.Clock, built.Character.Power, built.Character.PlayerDeeds, built.Character.Changes,
            claims, built.Arena.PartyRewards, spoils, built.Pet.PetAttention, built.Pet.TameClaims, built.Pet.PetGrowth, built.Dependencies.WorldId, built.Ground.Traits.IsArena);
        Combat.RecentHurters hurters = new(built.Ground.Simulation, built.Ground.Players);
        this.Hurters = hurters;
        this.Deaths = new Combat.MonsterDeathService(
            built.Ground.Simulation, hurters, built.Ground.ActorsByNetworkId, built.Treasure.TreasureGuards.TryTakeKilledLocked, built.Environment.BossEnd.TryTakeKilledLocked,
            this.Rewards, built.Ground.Traits.IsArena, position => built.Arena.Rift.Effects?.MonsterKilled(position), built.Treasure.Crypts.OnMonsterDiedLocked);
        built.Character.LateDeaths.Set(this.Deaths);
        StatusEffects.MonsterPulses pulses = new(built.Environment.BossFight, hurters, this.Rewards, this.Deaths);
        this.StatusPulses = new StatusEffects.StatusPulseService(
            built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Character.NeedsStatuses, new OwnerStatusList(built.Character.StatusEffects, built.Character.NeedsStatuses, built.Dependencies.TickRate),
            built.Hand.Oxygen, built.Character.Needs, built.Ground.Outbound, built.Character.Changes, this.Death, built.Character.Combat, this.Bouts, pulses);
    }

    internal BoutService Bouts { get; }

    internal PlayerDeathService Death { get; }

    internal Combat.MonsterDeathService Deaths { get; }

    internal Combat.RecentHurters Hurters { get; }

    internal Combat.MonsterRewardService Rewards { get; }

    internal StatusPulseService StatusPulses { get; }

    internal Needs.SurvivalEvents SurvivalEvents { get; }
}
