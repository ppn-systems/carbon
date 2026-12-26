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

        this.ArenaFallen = new Death.ArenaFallen(built.Arena.Tower, built.Arena.Rift, built.Ground.Traits.IsTower, built.Ground.Traits.IsRift);
        this.Death = new Death.PlayerDeathService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.Outbound, built.Ground.Tables, built.Ground.ActorsByNetworkId, built.Character.StatusEffects, built.Character.Persistence,
            built.Character.Commerce, built.Character.ProgressionService, built.Defence.Duels, built.Ground.Traits.IsRift, built.Ground.Clock, built.Character.Changes, built.Environment.Survival, built.Creature.Aggro, built.Environment.Revival, built.Arena.Warfield, this.ArenaFallen, built.Hand.Protection);

        this.Bouts = new Bouts.BoutService(
            built.Ground.Simulation, built.Character.Combat, built.Character.StatusEffects, built.Character.EnchantHooks, built.Character.ProgressionService, built.Defence.Duels, built.Ground.Clock, built.Character.Combat, built.Arena.Warfield, built.Environment.Survival, built.Hand.Mounts);
        built.Defence.LateDuelBouts.Set(this.Bouts);

        this.Claims = new Combat.KillClaims(built.Environment.WorldBoss, built.Treasure.TreasureGuards);
        this.Spoils = new Combat.KillSpoils(built.Treasure.MapSources, built.Settlement.Seasons);
        this.Rewards = new Combat.MonsterRewardService(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.ProgressionService, built.Character.Commerce, built.Ground.Environment, built.Creature.Creatures, built.Ground.Entropy, built.Ground.Tables, built.Ground.PartyShare,
            built.Settlement.WorldBounties, built.Character.Codex, built.Ground.LifecycleEvents, () => built.Ground.Shared.LifecycleObserver.OrNull is not null, built.Creature.MonsterIdByArchetype, built.Ground.Clock, built.Character.Power, built.Character.PlayerDeeds, built.Character.Changes,
            this.Claims, built.Arena.PartyRewards, this.Spoils, built.Pet.PetAttention, built.Pet.TameClaims, built.Pet.PetGrowth, built.Dependencies.WorldId, built.Ground.Traits.IsArena);
        this.Deaths = new Combat.MonsterDeathService(
            built.Ground.Simulation, built.Ground.Players, built.Ground.ActorsByNetworkId, built.Treasure.TreasureGuards.TryTakeKilledLocked, built.Environment.WorldBoss.TryTakeKilledLocked,
            this.Rewards, built.Ground.Traits.IsArena, built.Arena.Rift.OnRiftMonsterKilledLocked, built.Treasure.Crypts.OnMonsterDiedLocked);
        built.Character.LateDeaths.Set(this.Deaths);
        this.Pulses = new StatusEffects.MonsterPulses(built.Environment.WorldBoss, this.Rewards, this.Deaths);
        this.StatusPulses = new StatusEffects.StatusPulseService(
            built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Character.NeedsStatuses, new OwnerStatusList(built.Character.StatusEffects, built.Character.NeedsStatuses, built.Dependencies.TickRate),
            built.Hand.Oxygen, built.Character.Needs, built.Ground.Outbound, built.Character.Changes, this.Death, built.Character.Combat, this.Bouts, this.Pulses);
    }

    internal Death.ArenaFallen ArenaFallen { get; }

    internal BoutService Bouts { get; }

    internal Combat.KillClaims Claims { get; }

    internal PlayerDeathService Death { get; }

    internal Combat.MonsterDeathService Deaths { get; }

    internal StatusEffects.MonsterPulses Pulses { get; }

    internal Combat.MonsterRewardService Rewards { get; }

    internal Combat.KillSpoils Spoils { get; }

    internal StatusPulseService StatusPulses { get; }
}
