// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes damage, actions, lightning and sieges of one world.</summary>
internal sealed class ActionParts
{
    public ActionParts(WorldBlueprint built)
    {

        Combat.MonsterBlowReader blows = new(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.IncomingDamage, built.Creature.Creatures, built.Creature.CreatureCatalog);
        Combat.BlowToll toll = new(
            built.Defence.Duels, built.Hand.Wear, built.Ground.Clock, built.Hand.Boats, built.Hand.Mounts, built.Environment.Interruption, built.Ground.ChunkWorld);
        Combat.SurvivedBlow survived = new(
            built.Ground.Simulation,
            new Combat.LifeSteal(built.Ground.Simulation, built.Creature.Creatures),
            built.Character.MonsterHits,
            new Combat.ThornsReflection(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.MonsterDamage),
            built.Creature.Creatures,
            built.Ground.Clock);
        this.Damage = new Combat.PlayerDamage(
            built.Ground.Simulation,
            new Combat.PlayerHarm(built.Ground.Simulation, built.Arena.Tower.Fates, built.Ground.Clock),
            built.Character.IncomingDamage, built.Character.CombatAnnouncer, toll, built.Conflict.Death, survived);
        this.Strikes = new Combat.MonsterStrikes(
            built.Ground.Simulation, built.Ground.Players, built.Pet.PetAttention, blows, this.Damage, built.Hand.Projectiles, built.Arena.Rift.Effects);
        built.Creature.LateStrikes.Set(this.Strikes);
        this.Lightning = new(
            built.Environment.Storm,
            new Weather.LightningStrike(
                built.Dependencies.Weather, built.Ground.Rain, built.Ground.Simulation, built.Ground.Players, built.Ground.ChunkWorld,
                new Weather.LightningPlayerBlow(built.Ground.Simulation, built.Ground.Clock, toll, built.Character.CombatAnnouncer),
                new Weather.LightningMonsterBlow(built.Ground.Simulation, built.Character.CombatAnnouncer, built.Treasure.TreasureGuards, built.Conflict.Deaths, built.Environment.BossFight)));
        Combat.ShotPath path = new(built.Ground.Simulation, WorldDefaults.DefaultEntityRadius);
        Combat.ShotAfflictions afflictions = new(built.Character.StatusEffects, built.Ground.Entropy, built.Ground.Clock);
        this.ProjectileImpacts = new Combat.ShotImpacts(
            new Combat.ShotOnMonster(built.Ground.Players, built.Ground.Simulation, built.Character.MonsterDamage, afflictions),
            new Combat.ShotOnOpponent(built.Ground.Players, path, built.Conflict.BoutStrikes, afflictions),
            new Combat.ShotOnPlayer(built.Ground.Players, built.Ground.Simulation, path, this.Damage, built.Arena.Rift.Effects));
        Combat.SkillStatusService skillStatuses = new(built.Ground.Simulation, built.Character.StatusEffects, built.Ground.Entropy, built.Ground.Clock);
        HeldItemUse held = new(built.Hand.Acts, built.Ground.Tables, built.Ground.BagReplicator, built.Character.Codex, built.Character.Changes);
        Progression.SkillScrollService scrolls = new(
            built.Ground.Tables, built.Character.DerivedStats, held, built.Character.CombatAnnouncer, built.Ground.Simulation, built.Ground.BagReplicator);
        ConsumableUseService consumables = new(
            built.Environment.Meals,
            new FireworkLaunch(built.Ground.Cooldowns, built.Ground.Simulation, built.Character.CombatAnnouncer, built.Ground.Tables, held, built.Dependencies.TickRate),
            new ConsumableWait(built.Ground.Cooldowns, built.Ground.Tables, built.Dependencies.TickRate),
            new ScrollMapAndBaitUse(built.Pet.PetTaming, built.Treasure.MapUse, scrolls),
            new ConsumablePurpose(
                built.Character.AttributeAllocation, built.Character.Updates, built.Character.CombatAnnouncer, built.Ground.Simulation, new HornUse(built.Defence.WarHorn, built.Environment.BossHorn), built.Field.Journeys,
                built.Hand.Consumables),
            held,
            built.Treasure.MapUse);
        Combat.CriticalRolls criticals = new(built.Ground.Clock, built.Ground.Entropy, built.Character.DerivedStats);
        Combat.StrikeTargets targets = new(built.Ground.Simulation, built.Ground.ChunkWorld.Physics, built.Ground.Tables);
        Combat.DuelBlows duelBlows = new(targets, built.Conflict.BoutStrikes);
        PlayerRousing rousing = new(built.Environment.Rest, built.Hand.Protection);
        Combat.WeaponAttackService weapons = new(
            targets,
            built.Hand.SwingTarget,
            built.Hand.Stamina,
            built.Ground.Tables,
            built.Hand.Cadence,
            new Combat.WeaponShot(built.Character.CombatAnnouncer, built.Hand.Projectiles, criticals, built.Hand.Wear, built.Ground.Tables, built.Dependencies.TickRate),
            new Combat.MeleeSwing(built.Character.MonsterDamage, built.Building.PropSwing, held, criticals, duelBlows, built.Hand.Wear, built.Ground.Tables));
        Combat.SkillEffects skillEffects = new(
            new Combat.SelfCast(built.Ground.Simulation, built.Character.CombatAnnouncer, skillStatuses),
            new Combat.SkillVolley(built.Hand.Projectiles, criticals, built.Dependencies.TickRate),
            new Combat.SkillArea(targets, duelBlows, built.Character.MonsterDamage, criticals, skillStatuses),
            built.Character.CombatAnnouncer,
            built.Ground.Tables,
            built.Character.Changes);
        Combat.SkillCastService skillCasts = new(
            built.Ground.Tables,
            new Combat.SkillWaits(built.Ground.Cooldowns, built.Dependencies.TickRate),
            built.Hand.Stamina,
            rousing,
            new Combat.SkillAim(built.Ground.Simulation, built.Ground.ChunkWorld.Physics),
            skillEffects,
            built.Ground.Simulation);
        this.HeldItemKinds = new(built.Character.Needs, built.Ground.Tables);
        this.Actions = new PrimaryAction(
            new BodyState(built.Ground.Simulation, built.Hand.Vehicles),
            new HandSlot(built.Character.DerivedStats, built.Hand.Gear, built.Character.Changes),
            this.HeldItemKinds,
            consumables,
            built.Hand.Cadence,
            new SwingButton(
                rousing,
                built.Hand.Cadence,
                new KitUse(built.Hand.Cadence, built.Building.HandPlacement, held, built.Ground.Tables),
                weapons,
                built.Ground.Simulation),
            skillCasts);

        Construction.TrapField traps = new(built.Ground.ChunkWorld.Buildings, built.Dependencies.StructureCatalog, built.Dependencies.TileSize);
        this.Siege = new Construction.MonsterSiege(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Ground.Clock,
            traps,
            new Construction.TrapBites(
                built.Ground.Simulation, traps, built.Character.CombatAnnouncer, built.Building.Strikes, built.Settlement.Defence, built.Environment.BossFight, built.Conflict.Deaths),
            new Construction.SiegeBreaking(built.Ground.Simulation, built.Ground.ChunkWorld.Buildings, built.Building.Strikes, built.Dependencies.TileSize),
            built.Dependencies.TickRate);
    }

    internal PrimaryAction Actions { get; }

    internal Combat.PlayerDamage Damage { get; }

    internal Combat.MonsterStrikes Strikes { get; }

    internal HeldItemKinds HeldItemKinds { get; }

    internal Weather.LightningStep Lightning { get; }

    internal Combat.ShotImpacts ProjectileImpacts { get; }

    internal Construction.MonsterSiege Siege { get; }
}
