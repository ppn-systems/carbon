// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actions;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes damage, actions, lightning and sieges of one world.</summary>
internal sealed class ActionParts
{
    public ActionParts(WorldBlueprint built)
    {

        Combat.MonsterBlowReader blows = new(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.ProgressionService, built.Creature.Creatures, built.Creature.CreatureCatalog);
        this.Blows = new Combat.MonsterBlowReactions(built.Arena.Tower.Fates, built.Hand.Boats, built.Hand.Mounts, built.Environment.Interruption, built.Arena.Rift.Effects, built.Ground.ChunkWorld);
        this.Damage = new Combat.PlayerDamageService(
            built.Ground.Players, built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.ProgressionService, built.Character.Combat, built.Defence.Duels, built.Hand.Wear, built.Character.MonsterHits, built.Creature.Creatures,
            built.Creature.CreatureCatalog, blows, built.Hand.Projectiles, built.Ground.Clock, built.Conflict.Death, this.Blows, built.Pet.PetAttention);
        built.Creature.LateDamage.Set(this.Damage);
        this.Lightning = new(
            built.Environment.Storm,
            new Weather.LightningStrike(
                built.Dependencies.Weather, built.Ground.Rain, built.Ground.Simulation, built.Ground.Players, built.Environment.BossFight,
                new Weather.LightningPlayerBlow(built.Ground.Simulation, built.Ground.Clock, this.Blows, built.Character.Combat),
                new Weather.LightningMonsterBlow(built.Ground.Simulation, built.Character.Combat, built.Treasure.TreasureGuards, built.Ground.ActorsByNetworkId)));
        this.ProjectileImpacts = new Combat.ProjectileImpactService(
            built.Ground.Players, built.Ground.Simulation, built.Character.Combat, built.Character.StatusEffects, built.Ground.Entropy, this.Damage, built.Ground.Clock, built.Conflict.Bouts, this.Blows, AuthoritativeWorld.DefaultEntityRadius);
        Combat.SkillStatusService skillStatuses = new(built.Ground.Simulation, built.Character.StatusEffects, built.Ground.Entropy, built.Ground.Clock);
        HeldItemUse held = new(built.Hand.Acts, built.Ground.Tables, built.Ground.BagReplicator, built.Character.Codex, built.Character.Changes);
        Progression.SkillScrollService scrolls = new(
            built.Ground.Tables, built.Character.ProgressionService, built.Hand.Gear, held, built.Character.Combat, built.Ground.Simulation, built.Ground.BagReplicator);
        ConsumableUseService consumables = new(
            built.Environment.Meals,
            new FireworkLaunch(built.Ground.Cooldowns, built.Ground.Simulation, built.Character.Combat, built.Ground.Tables, held, built.Dependencies.TickRate),
            new ConsumableWait(built.Ground.Cooldowns, built.Ground.Tables, built.Dependencies.TickRate),
            new ScrollMapAndBaitUse(built.Pet.PetTaming, built.Treasure.MapUse, scrolls),
            new ConsumablePurpose(
                built.Character.ProgressionService, built.Character.Updates, built.Character.Combat, built.Ground.Simulation, built.Defence.WarHorn, built.Field.HomeRecalls,
                built.Hand.Consumables),
            held,
            built.Treasure.MapUse);
        Combat.CriticalRolls criticals = new(built.Ground.Clock, built.Ground.Entropy, built.Character.ProgressionService);
        Combat.StrikeTargets targets = new(built.Ground.Simulation, built.Character.Combat, built.Ground.Tables);
        Combat.DuelBlows duelBlows = new(targets, built.Conflict.Bouts);
        PlayerRousing rousing = new(built.Environment.Rest, built.Hand.Protection);
        Combat.WeaponAttackService weapons = new(
            targets,
            built.Hand.SwingTarget,
            built.Hand.Stamina,
            built.Ground.Tables,
            built.Hand.Cadence,
            new Combat.WeaponShot(built.Character.Combat, built.Hand.Projectiles, criticals, built.Hand.Wear, built.Ground.Tables, built.Dependencies.TickRate),
            new Combat.MeleeSwing(built.Character.Combat, built.Building.PropSwing, held, criticals, duelBlows, built.Hand.Wear, built.Ground.Tables));
        Combat.SkillEffects skillEffects = new(
            new Combat.SelfCast(built.Ground.Simulation, built.Character.Combat, skillStatuses),
            new Combat.SkillVolley(built.Hand.Projectiles, criticals, built.Dependencies.TickRate),
            new Combat.SkillArea(targets, duelBlows, built.Character.Combat, criticals, skillStatuses),
            built.Character.Combat,
            built.Ground.Tables,
            built.Character.Changes);
        Combat.SkillCastService skillCasts = new(
            built.Ground.Tables,
            new Combat.SkillWaits(built.Ground.Cooldowns, built.Dependencies.TickRate),
            built.Hand.Stamina,
            rousing,
            new Combat.SkillAim(built.Ground.Simulation, built.Character.Combat),
            skillEffects,
            built.Ground.Simulation);
        this.HeldItemKinds = new(built.Character.Needs, built.Ground.Tables);
        this.Actions = new PrimaryAction(
            new BodyState(built.Ground.Simulation, built.Hand.Vehicles),
            new HandSlot(built.Character.Inventory, built.Hand.Gear, built.Character.Changes),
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
                built.Ground.Simulation, traps, built.Character.Combat, built.Building.Strikes, built.Settlement.Defence, built.Environment.BossFight, built.Conflict.Deaths),
            new Construction.SiegeBreaking(built.Ground.Simulation, built.Ground.ChunkWorld.Buildings, built.Building.Strikes, built.Dependencies.TileSize),
            built.Dependencies.TickRate);
    }

    internal PrimaryAction Actions { get; }

    internal Combat.MonsterBlowReactions Blows { get; }

    internal Combat.PlayerDamageService Damage { get; }

    internal HeldItemKinds HeldItemKinds { get; }

    internal Weather.LightningStep Lightning { get; }

    internal Combat.ProjectileImpactService ProjectileImpacts { get; }

    internal Construction.MonsterSiege Siege { get; }
}
