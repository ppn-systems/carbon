// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Admin;
using Carbon.Application.World.Creative;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes creative mode, the administrator and the player requests of one world.</summary>
internal sealed class CommandParts
{
    public CommandParts(WorldBlueprint built)
    {
        Admin.BoutExits boutExits = new(built.Defence.Duels, built.Arena.Warfield);
        Creative.CreativeSwitch creativeSwitch = new(
            built.Ground.Simulation, built.Character.ProgressionService, built.Character.CodexSender, built.Character.Changes, built.Character.AchievementRecorder, AuthoritativeWorld.DefaultEntityRadius, WorldLayers.Player);
        Creative.CreativeAccess creativeAccess = new(
            built.Dependencies.SingleplayerMode,
            built.Dependencies.SingleplayerDefaultGameMode,
            built.Dependencies.SingleplayerCheatsOverride,
            built.Dependencies.RoleTracker);
        this.CreativeModes = new Creative.CreativeModes(built.Gate, built.Ground.Players, creativeAccess, creativeSwitch);
        this.CreativeFlight = new Creative.CreativeFlight(built.Gate, built.Ground.Players, creativeSwitch);
        this.CreativeHand = new Creative.CreativeHand(built.Gate, built.Ground.Players, built.Ground.Tables, built.Ground.BagReplicator, built.Character.Changes, built.Character.ProgressionService, built.Hand.Gear);

        Admin.AdminTargets adminTargets = new(built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld);
        Admin.WorldSelectorEvaluator selectors = new(
            built.Dependencies.TileSize, built.Ground.Simulation, built.Ground.Players, built.Ground.ActorsByNetworkId, built.Creature.CreatureCatalog, adminTargets);
        Admin.AdminBagChanges bagChanges = new(built.Ground.BagReplicator, built.Character.Changes);
        Admin.AdminLandmarkSearch landmarks = new(
            built.Gate, built.Ground.Generator, adminTargets, built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.TileSize);
        Admin.AdminActionTable acts = new(
            new Admin.WorldAdminNavigationService(built.Dependencies.WorldId, built.Dependencies.TileSize, built.Ground.Simulation, built.Ground.ChunkWorld, adminTargets, selectors, built.Settlement.Population, built.Character.Changes, built.Defence.Duels),
            new Admin.AdminGear(adminTargets, built.Ground.Tables, bagChanges, built.Hand.Gear, built.Character.Updates),
            new Admin.AdminGrants(
                adminTargets, built.Ground.Clock, built.Ground.BagReplicator, built.Character.Power, built.Character.Changes, built.Hand.Gear, built.Ground.Simulation),
            new Admin.AdminBag(adminTargets, built.Ground.Tables, built.Ground.Simulation, built.Creature.GroundLoot, bagChanges),
            new Admin.AdminSummons(adminTargets, built.Ground.Simulation, built.Ground.ChunkWorld, built.Creature.CreatureCatalog, built.Creature.Creatures, built.Dependencies.TileSize),
            new Admin.AdminKills(
                adminTargets, new Admin.AdminSlayer(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.Combat, built.Conflict.Death),
                built.Ground.ActorsByNetworkId, selectors, built.Ground.Players),
            new Admin.AdminVitals(adminTargets, built.Ground.Simulation, boutExits, built.Environment.Revival, built.Character.Changes),
            new Admin.AdminStatusEffects(adminTargets, built.Character.StatusEffects, boutExits),
            new Admin.AdminPrivileges(adminTargets, boutExits, this.CreativeModes),
            new Admin.WorldAdminEnvironmentService(built.Dependencies.TickRate, built.Ground.Environment, built.Ground.Players, built.Ground.Outbound, built.Ground.Clock),
            landmarks);
        this.Admin = new Admin.WorldAdminService(built.Dependencies.WorldId, acts, landmarks);
        this.AdminReads = new Admin.AdminReads(
            built.Gate, built.Dependencies.WorldId, built.Ground.Players, built.Character.ProgressionService, built.Ground.Environment, built.Ground.Clock);

        this.Enchanting = new Enchanting.EnchantingService(
            built.Gate, built.Ground.LivingPlayers, built.Character.Inventory, built.Character.Updates, built.Ground.BagReplicator, built.Ground.Tables, built.Character.ProgressionService, built.Character.Changes, built.Character.BagLocks);
        this.Sockets = new Sockets.SocketService(
            built.Gate, built.Ground.LivingPlayers, built.Character.Inventory, built.Character.Updates, built.Ground.BagReplicator, built.Character.ProgressionService, built.Character.Changes, built.Character.PlayerDeeds, built.Character.Chat);
        this.Wallets = new Commerce.PlayerWalletService(
            built.Gate, built.Ground.Players, built.Ground.LivingPlayers, built.Character.Inventory, built.Character.Updates, built.Ground.BagReplicator, built.Character.ProgressionService, built.Character.Changes);
        this.Bag = new Inventory.InventoryCommandService(
            built.Gate, built.Ground.Players, built.Ground.LivingPlayers, built.Ground.Simulation, built.Character.Inventory, built.Character.Updates, built.Ground.BagReplicator, built.Ground.Tables, built.Character.ProgressionService, built.Character.Changes,
            built.Ground.ChunkWorld, built.Character.Codex, built.Character.Power, built.Character.PlayerDeeds, built.Environment.FishingLines, built.Dependencies.TileSize, built.Ground.Traits.IsArena, built.Station.NearbyGoods);
        this.Enhancement = new Inventory.ForgeEnhancementService(
            built.Gate, built.Ground.Players, built.Ground.LivingPlayers, built.Character.Inventory, built.Character.Updates, built.Ground.Outbound, built.Ground.BagReplicator, built.Ground.Tables, built.Character.ProgressionService, built.Character.Changes,
            built.Character.Power, built.Character.PlayerDeeds);
        this.Shrines = new Shrines.ShrineService(
            built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Hand.Reach, built.Character.StatusEffects, built.Ground.Outbound, built.Ground.Clock, built.Character.Changes, built.Ground.Time, built.Hand.Mounts.IsRidingLocked, built.Dependencies.TickRate);
        this.Harvest = new Props.PropHarvestCommandService(
            built.Gate, built.Ground.ChunkWorld, built.Hand.PropStrikes, built.Hand.PropNotice, built.Hand.Reach, built.Hand.Stamina, built.Hand.Cadence, built.Ground.BagReplicator,
            built.Ground.Tables, built.Hand.Vehicles, built.Ground.Traits.IsBuildingForbidden, built.Ground.Commands);
        this.ChunkDeltas = new Replication.ChunkDeltaServer(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Settlement.VillageSites, built.Settlement.CavePortals, built.Ground.Flusher, built.Ground.Logger, built.Ground.Clock, built.Dependencies.TileSize, built.Dependencies.TickRate,
            AuthoritativeWorld.ChunkRequestReach);
    }

    internal WorldAdminService Admin { get; }

    internal AdminReads AdminReads { get; }

    internal Inventory.InventoryCommandService Bag { get; }

    internal Replication.ChunkDeltaServer ChunkDeltas { get; }

    internal CreativeFlight CreativeFlight { get; }

    internal CreativeHand CreativeHand { get; }

    internal CreativeModes CreativeModes { get; }

    internal Enchanting.EnchantingService Enchanting { get; }

    internal Inventory.ForgeEnhancementService Enhancement { get; }

    internal Props.PropHarvestCommandService Harvest { get; }

    internal Shrines.ShrineService Shrines { get; }

    internal Sockets.SocketService Sockets { get; }

    internal Commerce.PlayerWalletService Wallets { get; }
}
