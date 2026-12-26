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
            built.Character.Changes, built.Character.Persistence, built.Environment.Survival, built.Hand.Protection, built.Hand.Boats, built.Hand.Mounts, built.Ground.Tables, built.Building.HandPlacement, built.Field.FastTravel, built.Defence.WarHorn,
            built.Character.ProgressionService, built.Ground.Simulation, built.Character.Updates, built.Character.Combat, built.Pet.PetTaming, built.Treasure.MapUse, built.Character.Codex, built.Conflict.Bouts, skillStatuses);
        this.Actions = new PlayerActionService(
            built.Ground.Simulation,
            built.Dependencies.TickRate,
            WorldLayers.Monster,
            WorldLayers.Player,
            built.Ground.Tables,
            built.Ground.Clock,
            built.Ground.BagReplicator,
            built.Character.Combat,
            built.Hand.Projectiles,
            built.Hand.SwingTarget,
            built.Building.PropSwing,
            built.Character.Inventory,
            built.Character.Needs,
            built.Hand.Stamina,
            built.Hand.Consumables,
            actionContext,
            built.Ground.Entropy,
            built.Hand.Wear,
            built.Hand.Gear,
            built.Hand.Acts,
            () => built.Character.ProgressionService.Config);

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
