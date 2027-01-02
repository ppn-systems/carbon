// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Combat.Pulses;
using Carbon.Application.World.Death;
using Carbon.Application.World.Needs;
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
            new Death.FallSettlement(built.Arena.Warfield, built.Defence.Duels, (Death.IArenaFalls?)built.Arena.Tower.Fates ?? built.Arena.Rift.Fates),
            built.Hand.Protection,
            new Death.DeathEndings(built.Environment.Meals, built.Environment.Rest),
            built.Environment.FallenBody,
            new Death.DeathGold(
                built.Character.SaveHolds, built.Character.DerivedStats, built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables,
                built.Character.Throws, built.Ground.BagReplicator),
            this.DeathNotice,
            new Death.LifeEnding(
                LivesOf(built.Dependencies),
                () => built.Ground.Environment.ComputeDayNumber(built.Ground.Clock.CurrentTick, built.Dependencies.TickRate),
                built.Character.Changes, this.Spectators, built.Dependencies.AfterLifeEnded));

        Bouts.BoutDefeat defeat = new(built.Defence.Duels, built.Arena.Warfield);
        this.BoutStrikes = new BoutStrike(
            built.Ground.Simulation, built.Ground.ChunkWorld.Physics, built.Character.CombatAnnouncer, built.Character.EnchantHooks,
            built.Character.IncomingDamage, built.Ground.Clock, defeat);
        EatenMeal eaten = new(
            built.Ground.Tables, built.Character.Codex, built.Hand.Consumables,
            new Needs.KitchenBonus(built.Ground.ChunkWorld, built.Ground.Simulation, built.Dependencies.TileSize),
            built.Ground.BagReplicator, built.Character.Changes);
        this.SurvivalEvents = new(
            built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Character.Needs, eaten,
            new Starvation(built.Ground.Simulation, built.Character.Changes, this.Death, defeat, built.Character.CombatAnnouncer),
            built.Character.Changes);

        Combat.Kills.KillClaims claims = new(
            built.Environment.BossFight, built.Environment.BossEnd, built.Treasure.TreasureGuards, built.Treasure.CryptRefill, built.Arena.Rift.Effects,
            built.Ground.Traits.IsArena);
        Combat.Kills.KillPower killPower = new(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.DerivedStats, built.Character.Power, built.Arena.PartyNearby,
            built.Character.TrainingTrim);
        Combat.Kills.KillAnnouncement announcement = new(
            built.Ground.LifecycleEvents, built.Ground.Shared.LifecycleObserver, built.Character.DerivedStats, built.Creature.Creatures,
            built.Ground.Environment, built.Creature.MonsterIdByArchetype, built.Dependencies.WorldId);
        Combat.Kills.KillCredit credit = new(
            built.Settlement.BountyKills, built.Character.Codex, built.Character.PlayerDeeds, built.Character.Changes);
        Combat.Kills.KillSpoils spoils = new(
            new Combat.Kills.WornPieceDrop(built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables, built.Character.Throws),
            built.Treasure.MapSources, built.Settlement.TokenDrop);
        Combat.Kills.KillLoot loot = new(
            built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables, built.Character.Throws, built.Character.DerivedStats,
            new Commerce.BonusLootRolls(built.Creature.Creatures, built.Ground.Environment), spoils);
        this.HitPay = new Combat.Damage.HitPay(built.Ground.ActorsByNetworkId, claims, built.Pet.PetAttention, built.Pet.TameClaims, killPower);
        this.KillPay = new Combat.Kills.KillPay(built.Arena.PartyNearby, loot, built.Pet.PetGrowth, killPower, announcement, credit);
        Combat.RecentHurters hurters = new(built.Ground.Simulation, built.Ground.Players);
        this.Hurters = hurters;
        this.Deaths = new Combat.Kills.MonsterDeath(
            built.Ground.Simulation, hurters, built.Ground.ActorsByNetworkId, claims, this.HitPay, this.KillPay);
        built.Character.LateDeaths.Set(this.Deaths);
        this.StatusPulses = new StatusPulses(
            built.Ground.Simulation, built.Ground.Players,
            new PlayerPulses(
                built.Ground.Simulation, new Bouts.BoutPulse(built.Ground.Simulation, built.Character.CombatAnnouncer, defeat), built.Character.CombatAnnouncer,
                this.Death, built.Hand.Oxygen, built.Ground.Clock),
            new MonsterPulses(built.Ground.Simulation, built.Ground.Players, this.Deaths, built.Character.CombatAnnouncer));
        this.OwnerStatuses = new OwnerStatusSync(
            built.Character.StatusEffects, built.Character.NeedsStatuses, built.Character.Needs,
            new OwnerStatusList(built.Character.StatusEffects, built.Character.NeedsStatuses, built.Dependencies.TickRate),
            built.Ground.Outbound, built.Character.Changes);
    }

    internal Players.Activities.Spectators Spectators { get; }

    internal Death.DeathNotice DeathNotice { get; }

    internal BoutStrike BoutStrikes { get; }

    internal PlayerDeath Death { get; }

    internal Death.RevivalPrice RevivalPrice { get; }

    internal Combat.Kills.MonsterDeath Deaths { get; }

    internal Combat.RecentHurters Hurters { get; }

    internal Combat.Damage.HitPay HitPay { get; }

    internal Combat.Kills.KillPay KillPay { get; }

    internal StatusPulses StatusPulses { get; }

    internal OwnerStatusSync OwnerStatuses { get; }

    internal SurvivalEvents SurvivalEvents { get; }

    // A world of one life that cannot store an end must not start: the fallen would come back.
    private static CharacterStore? LivesOf(AuthoritativeWorldDependencies dependencies) =>
        !dependencies.Rules.IsOneLife
            ? null
            : dependencies.Lives ?? throw new InvalidOperationException("A world of one life needs a store that keeps a life's end.");
}
