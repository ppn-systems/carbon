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

        this.RevivalPrice = new(built.Ground.Tables);
        this.Death = new Death.PlayerDeath(
            new Death.FallSettlement(built.Arena.Warfield, built.Defence.Duels, built.Arena.Tower.Fates, built.Arena.Rift.Fates),
            new Death.DeathEndings(built.Hand.Protection, built.Environment.Meals, built.Environment.Rest),
            built.Environment.FallenBody,
            new Death.DeathGold(built.Character.SaveHolds, built.Character.Commerce, built.Character.ProgressionService),
            new Death.DeathNotice(built.Ground.Outbound, built.Ground.ActorsByNetworkId, built.Ground.Tables, this.RevivalPrice),
            built.Character.Changes);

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

        Combat.KillClaims claims = new(
            built.Environment.BossFight, built.Environment.BossEnd, built.Treasure.TreasureGuards, built.Treasure.CryptRefill, built.Arena.Rift.Effects,
            built.Ground.Traits.IsArena);
        Combat.KillSpoils spoils = new(built.Treasure.MapSources, built.Settlement.TokenDrop);
        Combat.KillPower killPower = new(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.ProgressionService, built.Character.Power, built.Arena.PartyNearby);
        Combat.KillAnnouncement announcement = new(
            built.Ground.LifecycleEvents, built.Ground.Shared.LifecycleObserver, built.Character.ProgressionService, built.Creature.Creatures,
            built.Ground.Environment, built.Creature.MonsterIdByArchetype, built.Dependencies.WorldId);
        Combat.KillCredit credit = new(
            built.Settlement.BountyKills, built.Character.Codex, built.Character.PlayerDeeds, built.Character.Changes);
        Combat.WornPieceDrop wornPiece = new(built.Character.Commerce, built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables);
        Combat.KillLoot loot = new(
            built.Character.Commerce, built.Character.ProgressionService, built.Ground.Environment, built.Creature.Creatures, wornPiece, spoils);
        this.HitPay = new Combat.HitPay(built.Ground.ActorsByNetworkId, claims, built.Pet.PetAttention, built.Pet.TameClaims, killPower);
        this.KillPay = new Combat.KillPay(built.Arena.PartyNearby, loot, built.Pet.PetGrowth, killPower, announcement, credit);
        Combat.RecentHurters hurters = new(built.Ground.Simulation, built.Ground.Players);
        this.Hurters = hurters;
        this.Deaths = new Combat.MonsterDeath(
            built.Ground.Simulation, hurters, built.Ground.ActorsByNetworkId, claims, this.HitPay, this.KillPay);
        built.Character.LateDeaths.Set(this.Deaths);
        this.StatusPulses = new StatusEffects.StatusPulseService(
            built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects, built.Character.NeedsStatuses, new OwnerStatusList(built.Character.StatusEffects, built.Character.NeedsStatuses, built.Dependencies.TickRate),
            built.Hand.Oxygen, built.Character.Needs, built.Ground.Outbound, built.Character.Changes, this.Death, built.Character.Combat, this.Bouts, this.Deaths);
    }

    internal BoutService Bouts { get; }

    internal PlayerDeath Death { get; }

    internal Death.RevivalPrice RevivalPrice { get; }

    internal Combat.MonsterDeath Deaths { get; }

    internal Combat.RecentHurters Hurters { get; }

    internal Combat.HitPay HitPay { get; }

    internal Combat.KillPay KillPay { get; }

    internal StatusPulseService StatusPulses { get; }

    internal Needs.SurvivalEvents SurvivalEvents { get; }
}
