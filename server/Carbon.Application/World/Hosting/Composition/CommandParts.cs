// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Admin;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Props;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes creative mode, the administrator and the player requests of one world.</summary>
internal sealed class CommandParts
{
    public CommandParts(WorldBlueprint built)
    {

        this.BoutExits = new Admin.BoutExits(built.Defence.Duels, built.Arena.Warfield);
        Creative.CreativeSwitch creativeSwitch = new(
            built.Ground.Simulation, built.Character.ProgressionService, built.Character.CodexSender, built.Character.Changes, built.Character.AchievementRecorder, AuthoritativeWorld.DefaultEntityRadius, WorldLayers.Player);
        Creative.CreativeAccess creativeAccess = new(
            built.Dependencies.SingleplayerMode,
            built.Dependencies.SingleplayerDefaultGameMode,
            built.Dependencies.SingleplayerCheatsOverride,
            built.Dependencies.RoleTracker);
        this.CreativeModes = new Creative.CreativeModes(built.Gate, built.Ground.Players, creativeAccess, creativeSwitch);
        this.CreativeFlight = new Creative.CreativeFlight(built.Gate, built.Ground.Players, creativeSwitch);
        this.CreativeHand = new Creative.CreativeHand(built.Gate, built.Ground.Players, built.Ground.Tables, built.Ground.Outbound, built.Character.Changes, built.Character.ProgressionService, built.Hand.Gear);

        Admin.AdminTargets adminTargets = new(built.Ground.Players, built.Ground.Simulation);
        Admin.WorldSelectorEvaluator selectors = new(
            built.Dependencies.TileSize, built.Ground.Simulation, built.Ground.ChunkWorld, built.Ground.Players, built.Ground.ActorsByNetworkId, built.Creature.CreatureCatalog, adminTargets);
        this.Admin = new Admin.WorldAdminService(
            built.Gate, built.Dependencies.WorldId, built.Dependencies.TileSize, built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Ground.Generator, built.Ground.Environment, built.Character.ProgressionService, built.Ground.Clock, adminTargets,
            new Admin.WorldAdminNavigationService(built.Dependencies.WorldId, built.Dependencies.TileSize, built.Ground.Simulation, built.Ground.ChunkWorld, adminTargets, selectors, built.Settlement.Population, built.Character.Changes, built.Defence.Duels),
            new Admin.WorldAdminInventoryService(built.Ground.Simulation, built.Ground.Outbound, built.Ground.Tables, built.Creature.GroundLoot, adminTargets, built.Ground.Clock, built.Character.Changes, built.Hand.Gear, built.Character.Power, built.Character.Updates),
            new Admin.WorldAdminCombatService(
                built.Dependencies.TileSize, WorldLayers.Monster, WorldLayers.Player, built.Ground.Simulation, built.Ground.ChunkWorld, built.Ground.Players, built.Ground.ActorsByNetworkId, built.Creature.CreatureCatalog, built.Creature.Creatures,
                built.Character.StatusEffects, adminTargets, selectors, built.Character.Combat, this.BoutExits, built.Conflict.Death, built.Environment.Revival, built.Character.Changes, this.CreativeModes),
            new Admin.WorldAdminEnvironmentService(built.Dependencies.TickRate, built.Ground.Environment, built.Ground.Players, built.Ground.Outbound, built.Ground.Clock));

        this.Enchanting = new Enchanting.EnchantingService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Character.Inventory, built.Character.Updates, built.Ground.Outbound, built.Ground.Tables, built.Character.ProgressionService, built.Character.Changes, built.Character.BagLocks);
        this.Sockets = new Sockets.SocketService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Character.Inventory, built.Character.Updates, built.Ground.Outbound, built.Character.ProgressionService, built.Character.Changes, built.Character.PlayerDeeds, built.Character.Chat);
        this.Wallets = new Commerce.PlayerWalletService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Character.Inventory, built.Character.Updates, built.Ground.Outbound, built.Character.ProgressionService, built.Character.Changes);
        this.Bag = new Inventory.InventoryCommandService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Character.Inventory, built.Character.Updates, built.Ground.Outbound, built.Ground.Tables, built.Character.ProgressionService, built.Character.Changes,
            built.Ground.ChunkWorld, built.Character.Codex, built.Character.Power, built.Character.PlayerDeeds, built.Environment.FishingLines, built.Dependencies.TileSize, built.Ground.Traits.IsArena, built.Station.Chests);
        this.Enhancement = new Inventory.ForgeEnhancementService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Character.Inventory, built.Character.Updates, built.Ground.Outbound, built.Ground.Tables, built.Character.ProgressionService, built.Character.Changes,
            built.Character.Power, built.Character.PlayerDeeds);
        this.Shrines = new Shrines.ShrineService(
            built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Hand.Reach, built.Character.StatusEffects, built.Ground.Outbound, built.Ground.Clock, built.Character.Changes, built.Ground.Time, built.Hand.Mounts.IsRidingLocked, built.Dependencies.TickRate);
        built.Hand.Props.YieldMultiplier = state =>
            built.Character.StatusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held) ? held.HarvestYieldMultiplier(built.Character.StatusEffects.Catalog) : 1f;
        if (built.Dependencies.ClosedArrivalGround)
        {
            this.ArrivalGround = new Hosting.ArrivalGround(
                built.Dependencies.WorldKind == WorldKind.Overworld ? WorldTerrain.TileOf(built.Ground.ChunkWorld.SpawnWorldPosition, built.Dependencies.TileSize) : null, built.Ground.Generator.Caves, built.Creature.Construction.Catalog);
        }

        this.Reserved = new Construction.ReservedGround(built.Environment.WorldBoss, this.ArrivalGround);
        this.Saplings = new SaplingPlanting(built.Hand.PropRegrowth, this.ArrivalGround, built.Ground.Traits.IsBuildingForbidden);
        this.Building = new Construction.BuildingService(
            built.Gate, built.Ground.Players, built.Creature.Construction, built.Creature.Permissions, built.Creature.Doors, built.Hand.Reach, built.Ground.Area, built.Ground.Outbound,
            built.Ground.Tables, built.Hand.Stamina, this.Reserved, this.Saplings,
            new Construction.PlayerMaterialSource(built.Creature.Construction, built.Ground.Simulation, built.Creature.GroundLoot, built.Ground.Outbound, built.Character.Changes, built.Station.Chests, built.Character.BagLocks), built.Dependencies.TileSize, built.Dependencies.TickRate,
            built.Ground.Traits.IsBuildingForbidden, built.Ground.ChunkWorld.Buildings);
        this.StructureCompletion = new Construction.StructureCompletion(built.Station.Chests, this.Building, built.Creature.Construction, built.Ground.Players, built.Character.AchievementRecorder, built.Character.QuestGoals);
        this.Harvest = new Props.PropHarvestCommandService(
            built.Gate, built.Ground.ChunkWorld, built.Hand.Props, built.Hand.Reach, built.Ground.Cooldowns, built.Hand.Stamina, built.Character.Needs, built.Ground.Area, built.Character.Updates, built.Ground.Outbound,
            built.Ground.Tables, built.Hand.Vehicles, built.Dependencies.TickRate, built.Ground.Traits.IsBuildingForbidden);
        this.ChunkDeltas = new Replication.ChunkDeltaServer(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Settlement.VillageSites, built.Settlement.CavePortals, built.Ground.Flusher, built.Ground.Logger, built.Ground.Clock, built.Dependencies.TileSize, built.Dependencies.TickRate,
            AuthoritativeWorld.ChunkRequestReach);
    }

    internal WorldAdminService Admin { get; }

    internal Hosting.ArrivalGround? ArrivalGround { get; }

    internal Inventory.InventoryCommandService Bag { get; }

    internal Admin.BoutExits BoutExits { get; }

    internal Construction.BuildingService Building { get; }

    internal Replication.ChunkDeltaServer ChunkDeltas { get; }

    internal CreativeFlight CreativeFlight { get; }

    internal CreativeHand CreativeHand { get; }

    internal CreativeModes CreativeModes { get; }

    internal Enchanting.EnchantingService Enchanting { get; }

    internal Inventory.ForgeEnhancementService Enhancement { get; }

    internal Props.PropHarvestCommandService Harvest { get; }

    internal Construction.ReservedGround Reserved { get; }

    internal SaplingPlanting Saplings { get; }

    internal Shrines.ShrineService Shrines { get; }

    internal Sockets.SocketService Sockets { get; }

    internal Construction.StructureCompletion StructureCompletion { get; }

    internal Commerce.PlayerWalletService Wallets { get; }
}
