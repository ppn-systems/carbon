// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Death;
using Carbon.Application.World.StatusEffects;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes death, bouts and what a monster leaves of one world.</summary>
internal sealed class ConflictParts
{
    public ConflictParts(WorldBlueprint built)
    {

        this.RevivalPrice = new(built.Ground.Tables);
        this.Spectators = new(
            built.Ground.Simulation, built.Ground.Players, built.Ground.Visibility, built.Pet.PetSpawner, built.Environment.FallenBody,
            built.Ground.Shared.Spectators);
        this.DeathNotice = new(built.Ground.Outbound, built.Ground.ActorsByNetworkId, built.Ground.Tables, this.RevivalPrice);
        this.Death = new Death.PlayerDeath(
            new Death.FallSettlement(built.Arena.Warfield, built.Defence.Duels, built.Arena.Tower.Fates, built.Arena.Rift.Fates),
            built.Hand.Protection,
            new Death.DeathEndings(built.Environment.Meals, built.Environment.Rest),
            built.Environment.FallenBody,
            new Death.DeathGold(
                built.Character.SaveHolds, built.Character.ProgressionService, built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables,
                built.Character.Throws, built.Ground.BagReplicator),
            this.DeathNotice,
            new Death.LifeEnding(
                LivesOf(built.Dependencies),
                () => built.Ground.Environment.ComputeDayNumber(built.Ground.Clock.CurrentTick, built.Dependencies.TickRate),
                built.Character.Changes, this.Spectators));

        Bouts.BoutDefeat defeat = new(built.Defence.Duels, built.Arena.Warfield);
        this.BoutStrikes = new Bouts.BoutStrike(
            built.Ground.Simulation, built.Character.Combat, built.Character.StatusEffects, built.Character.EnchantHooks,
            built.Character.ProgressionService, built.Ground.Clock, defeat);
        Needs.EatenMeal eaten = new(
            built.Ground.Tables, built.Character.Codex, built.Hand.Consumables,
            new Needs.KitchenBonus(built.Ground.ChunkWorld, built.Ground.Simulation, built.Dependencies.TileSize),
            built.Ground.BagReplicator, built.Character.Changes);
        this.SurvivalEvents = new(
            built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Character.Needs, eaten,
            new Needs.Starvation(built.Ground.Simulation, built.Character.Changes, this.Death, defeat, built.Character.Combat),
            built.Character.Changes);

        Combat.KillClaims claims = new(
            built.Environment.BossFight, built.Environment.BossEnd, built.Treasure.TreasureGuards, built.Treasure.CryptRefill, built.Arena.Rift.Effects,
            built.Ground.Traits.IsArena);
        Combat.KillPower killPower = new(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.ProgressionService, built.Character.Power, built.Arena.PartyNearby,
            built.Ground.Time, built.Dependencies.SingleplayerMode);
        Combat.KillAnnouncement announcement = new(
            built.Ground.LifecycleEvents, built.Ground.Shared.LifecycleObserver, built.Character.ProgressionService, built.Creature.Creatures,
            built.Ground.Environment, built.Creature.MonsterIdByArchetype, built.Dependencies.WorldId);
        Combat.KillCredit credit = new(
            built.Settlement.BountyKills, built.Character.Codex, built.Character.PlayerDeeds, built.Character.Changes);
        Combat.KillSpoils spoils = new(
            new Combat.WornPieceDrop(built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables, built.Character.Throws),
            built.Treasure.MapSources, built.Settlement.TokenDrop);
        Combat.KillLoot loot = new(
            built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables, built.Character.Throws, built.Character.ProgressionService,
            new Commerce.BonusLootRolls(built.Creature.Creatures, built.Ground.Environment), spoils);
        this.HitPay = new Combat.HitPay(built.Ground.ActorsByNetworkId, claims, built.Pet.PetAttention, built.Pet.TameClaims, killPower);
        this.KillPay = new Combat.KillPay(built.Arena.PartyNearby, loot, built.Pet.PetGrowth, killPower, announcement, credit);
        Combat.RecentHurters hurters = new(built.Ground.Simulation, built.Ground.Players);
        this.Hurters = hurters;
        this.Deaths = new Combat.MonsterDeath(
            built.Ground.Simulation, hurters, built.Ground.ActorsByNetworkId, claims, this.HitPay, this.KillPay);
        built.Character.LateDeaths.Set(this.Deaths);
        this.StatusPulses = new StatusEffects.StatusPulses(
            built.Ground.Simulation, built.Ground.Players,
            new StatusEffects.PlayerPulses(
                built.Ground.Simulation, new Bouts.BoutPulse(built.Ground.Simulation, built.Character.Combat, defeat), built.Character.Combat,
                this.Death, built.Hand.Oxygen),
            new StatusEffects.MonsterPulses(built.Ground.Simulation, built.Ground.Players, this.Deaths, built.Character.Combat));
        this.OwnerStatuses = new StatusEffects.OwnerStatusSync(
            built.Character.StatusEffects, built.Character.NeedsStatuses, built.Character.Needs,
            new OwnerStatusList(built.Character.StatusEffects, built.Character.NeedsStatuses, built.Dependencies.TickRate),
            built.Ground.Outbound, built.Character.Changes);
    }

    internal Players.Spectators Spectators { get; }

    internal Death.DeathNotice DeathNotice { get; }

    internal BoutStrike BoutStrikes { get; }

    internal PlayerDeath Death { get; }

    internal Death.RevivalPrice RevivalPrice { get; }

    internal Combat.MonsterDeath Deaths { get; }

    internal Combat.RecentHurters Hurters { get; }

    internal Combat.HitPay HitPay { get; }

    internal Combat.KillPay KillPay { get; }

    internal StatusPulses StatusPulses { get; }

    internal OwnerStatusSync OwnerStatuses { get; }

    internal Needs.SurvivalEvents SurvivalEvents { get; }

    // A world of one life that cannot store an end must not start: the fallen would come back.
    private static ILifeStore? LivesOf(AuthoritativeWorldDependencies dependencies) =>
        !dependencies.Rules.IsOneLife
            ? null
            : dependencies.Lives ?? throw new InvalidOperationException("A world of one life needs a store that keeps a life's end.");
}
