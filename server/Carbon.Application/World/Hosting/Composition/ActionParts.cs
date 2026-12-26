// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actions;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes damage, actions and sieges of one world.</summary>
internal sealed class ActionParts
{
    public ActionParts(WorldBlueprint built)
    {

        Combat.MonsterBlowReader blows = new(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.ProgressionService, built.Creature.Creatures, built.Creature.CreatureCatalog);
        this.Blows = new Combat.MonsterBlowReactions(built.Arena.Tower.Fates, built.Hand.Boats, built.Hand.Mounts, built.Environment.Survival, built.Arena.Rift.Effects, built.Ground.ChunkWorld);
        this.Damage = new Combat.PlayerDamageService(
            built.Ground.Players, built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.ProgressionService, built.Character.Combat, built.Defence.Duels, built.Hand.Wear, built.Character.MonsterHits, built.Creature.Creatures,
            built.Creature.CreatureCatalog, blows, built.Hand.Projectiles, built.Ground.Clock, built.Conflict.Death, this.Blows, built.Pet.PetAttention);
        built.Creature.LateDamage.Set(this.Damage);
        this.ProjectileImpacts = new Combat.ProjectileImpactService(
            built.Ground.Players, built.Ground.Simulation, built.Character.Combat, built.Character.StatusEffects, built.Ground.Entropy, this.Damage, built.Ground.Clock, built.Conflict.Bouts, this.Blows, AuthoritativeWorld.DefaultEntityRadius);
        Combat.SkillStatusService skillStatuses = new(built.Ground.Simulation, built.Character.StatusEffects, built.Ground.Entropy, built.Ground.Clock);
        PlayerActionContext actionContext = new(
            built.Character.Changes, built.Character.Persistence, built.Environment.Survival, built.Hand.Protection, built.Hand.Boats, built.Hand.Mounts, built.Building.HandPlacement,
            built.Conflict.Bouts, skillStatuses);
        HeldItemUse held = new(built.Hand.Acts, built.Ground.Tables, built.Ground.BagReplicator, built.Character.Codex, built.Character.Changes);
        Progression.SkillScrollService scrolls = new(
            built.Ground.Tables, built.Character.ProgressionService, built.Hand.Gear, held, built.Character.Combat, built.Ground.Simulation, built.Ground.BagReplicator);
        ConsumableUseService consumables = new(
            built.Environment.Survival,
            new FireworkLaunch(built.Ground.Cooldowns, built.Ground.Simulation, built.Character.Combat, built.Ground.Tables, held, built.Dependencies.TickRate),
            new ConsumableWait(built.Ground.Cooldowns, built.Ground.Tables, built.Dependencies.TickRate),
            new ScrollMapAndBaitUse(built.Pet.PetTaming, built.Treasure.MapUse, scrolls),
            new ConsumablePurpose(
                built.Character.ProgressionService, built.Character.Updates, built.Character.Combat, built.Ground.Simulation, built.Defence.WarHorn, built.Field.FastTravel,
                built.Hand.Consumables),
            held,
            built.Treasure.MapUse);
        this.Actions = new PlayerActionService(
            built.Ground.Simulation,
            built.Dependencies.TickRate,
            WorldLayers.Monster,
            WorldLayers.Player,
            built.Ground.Tables,
            built.Ground.BagReplicator,
            built.Character.Combat,
            built.Hand.Projectiles,
            built.Hand.SwingTarget,
            built.Building.PropSwing,
            built.Character.Inventory,
            built.Character.Needs,
            built.Hand.Stamina,
            consumables,
            held,
            new Combat.CriticalRolls(built.Ground.Clock, built.Ground.Entropy, built.Character.ProgressionService),
            built.Ground.Cooldowns,
            actionContext,
            built.Hand.Wear,
            built.Hand.Gear);

        Construction.TrapField traps = new(built.Ground.ChunkWorld.Buildings, built.Dependencies.StructureCatalog, built.Dependencies.TileSize);
        this.Siege = new Construction.MonsterSiege(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Ground.Clock,
            traps,
            new Construction.TrapBites(
                built.Ground.Simulation, traps, built.Character.Combat, built.Building.Strikes, built.Settlement.Defence, built.Environment.BossFight, built.Conflict.Deaths),
            new Construction.SiegeBreaking(built.Ground.Simulation, built.Ground.ChunkWorld.Buildings, built.Building.Strikes, built.Dependencies.TileSize),
            built.Dependencies.TickRate);
    }

    internal PlayerActionService Actions { get; }

    internal Combat.MonsterBlowReactions Blows { get; }

    internal Combat.PlayerDamageService Damage { get; }

    internal Combat.ProjectileImpactService ProjectileImpacts { get; }

    internal Construction.MonsterSiege Siege { get; }
}
