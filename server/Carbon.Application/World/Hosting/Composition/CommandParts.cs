// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Admin;
using Carbon.Application.World.Core;
using Carbon.Application.World.Creative;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes creative mode, the administrator and the player requests of one world.</summary>
internal sealed class CommandParts
{
    public CommandParts(WorldBlueprint built)
    {
        Admin.BoutExits boutExits = new(built.Defence.Duels, built.Arena.Warfield);
        Creative.CreativeSwitch creativeSwitch = new(
            built.Ground.Simulation, built.Character.DerivedStats, built.Character.CodexSender, built.Character.Changes, built.Character.AchievementRecorder, WorldDefaults.DefaultEntityRadius, WorldLayers.Player);
        Creative.CreativeAccess creativeAccess = new(
            built.Dependencies.SingleplayerMode,
            built.Dependencies.SingleplayerDefaultGameMode,
            built.Dependencies.SingleplayerCheatsOverride,
            built.Dependencies.RoleTracker);
        this.CreativeModes = new Creative.CreativeModes(built.Gate, built.Ground.Players, creativeAccess, creativeSwitch);
        this.CreativeFlight = new Creative.CreativeFlight(built.Gate, built.Ground.Players, creativeSwitch);
        this.CreativeHand = new Creative.CreativeHand(built.Gate, built.Ground.Players, built.Ground.Tables, built.Ground.BagReplicator, built.Character.Changes, built.Character.DerivedStats, built.Hand.Gear);

        Admin.AdminTargets adminTargets = new(built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld);
        Admin.WorldSelectorEvaluator selectors = new(
            built.Dependencies.TileSize, built.Ground.Simulation, built.Ground.Players, built.Ground.ActorsByNetworkId, built.Creature.CreatureCatalog, adminTargets);
        Admin.Acts.AdminBagChanges bagChanges = new(built.Ground.BagReplicator, built.Character.Changes);
        Admin.Navigation.AdminLandmarkSearch landmarks = new(
            built.Gate, built.Ground.Generator, adminTargets, built.Dependencies.TileSize);
        Admin.AdminActionTable acts = new(
            new Admin.Navigation.WorldAdminNavigationService(built.Dependencies.WorldId, built.Dependencies.TileSize, built.Ground.Simulation, built.Ground.ChunkWorld, adminTargets, selectors,
                new Admin.Navigation.AdminTeleport(
                    built.Dependencies.TileSize, built.Ground.Simulation, built.Ground.ChunkWorld, built.Settlement.Population,
                    built.Character.Changes, built.Defence.Duels)),
            new Admin.Acts.AdminGear(adminTargets, built.Ground.Tables, bagChanges, built.Hand.Gear, built.Character.Updates),
            new Admin.Acts.AdminGrants(
                adminTargets, built.Ground.Clock, built.Ground.BagReplicator, built.Character.Power, built.Character.Changes, built.Hand.Gear, built.Ground.Simulation),
            new Admin.Acts.AdminBag(adminTargets, built.Ground.Tables, built.Ground.Simulation, built.Creature.GroundLoot, bagChanges),
            new Admin.Acts.AdminSummons(adminTargets, built.Ground.Simulation, built.Ground.ChunkWorld, built.Creature.CreatureCatalog, built.Creature.Creatures, built.Dependencies.TileSize),
            new Admin.Acts.AdminKills(
                adminTargets, new Admin.Acts.AdminSlayer(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.CombatAnnouncer, built.Conflict.Death),
                built.Ground.ActorsByNetworkId, selectors, built.Ground.Players),
            new Admin.Acts.AdminVitals(adminTargets, built.Ground.Simulation, boutExits, built.Environment.Revival, built.Character.Changes),
            new Admin.Acts.AdminStatusEffects(adminTargets, built.Character.StatusEffects, boutExits),
            new Admin.Acts.AdminPrivileges(adminTargets, boutExits, this.CreativeModes),
            new Admin.Acts.WorldAdminEnvironmentService(built.Dependencies.TickRate, built.Ground.Environment, built.Ground.EnvironmentBroadcast, built.Ground.Clock),
            landmarks);
        this.Admin = new Admin.WorldAdminService(built.Dependencies.WorldId, acts, landmarks);
        this.AdminReads = new Admin.AdminReads(
            built.Gate, built.Dependencies.WorldId, built.Ground.Players, built.Character.DerivedStats, built.Ground.Environment, built.Ground.Clock);

        Inventory.BagAftermath bagAftermath = new(
            built.Character.DerivedStats, built.Character.Changes, built.Ground.BagReplicator, built.Character.Updates);
        Inventory.BagWorkRunner works = new(built.Gate, built.Ground.Players, built.Ground.LivingPlayers, built.Ground.Simulation, bagAftermath);
        this.Mending = new Enchanting.SelfMendingGear(built.Ground.Tables, built.Ground.BagReplicator, built.Character.Changes, built.Character.BagLocks);
        this.HotbarSelection = new Inventory.Slots.HotbarSelection(
            built.Gate, built.Ground.Players, built.Character.DerivedStats, built.Character.Changes, built.Character.Updates, built.Ground.Simulation,
            built.Environment.FishingLines);
        this.SlotArrangement = new Inventory.Slots.SlotArrangement(works, built.Ground.Tables);
        this.ItemDrop = new Inventory.Slots.ItemDrop(
            works, built.Ground.Tables, built.Ground.Clock, built.Creature.GroundLoot, built.Dependencies.TickRate, built.Ground.Traits.IsArena);
        this.CraftWork = new Inventory.Forge.CraftWork(
            works, built.Ground.Tables, new Inventory.Forge.BagCraft(built.Character.Venues, built.Ground.Tables, built.Ground.Clock, built.Station.NearbyGoods),
            built.Character.Power, built.Character.Codex, built.Character.PlayerDeeds, built.Character.Venues);
        this.EnhanceWork = new Inventory.Forge.EnhanceWork(
            works, built.Character.Venues, built.Ground.Tables, built.Ground.Clock, built.Ground.Entropy,
            new Inventory.Forge.EnhancementNews(built.Character.PlayerDeeds, built.Character.Power, built.Ground.Tables, built.Ground.Players, built.Ground.Outbound));
        this.RepairWork = new Inventory.Forge.RepairWork(works, built.Character.Venues, built.Ground.Tables, built.Ground.Clock);
        this.EnchantWork = new Enchanting.EnchantWork(works, built.Character.Venues, built.Ground.Tables, built.Ground.Clock, built.Ground.Entropy);
        this.SocketWork = new Sockets.SocketWork(
            works, built.Character.Venues, built.Ground.Tables, built.Ground.Clock, built.Ground.Entropy, built.Character.PlayerDeeds, built.Character.Chat);
        this.DrillWork = new Sockets.DrillWork(works, built.Character.Venues, built.Ground.Tables, built.Ground.Clock, built.Ground.Entropy);
        Shrines.ShrineRules shrineRules = new(built.Ground.ChunkWorld, built.Character.StatusEffects, built.Character.Changes, built.Ground.Time);
        this.ShrineNews = new Shrines.ShrineNews(shrineRules, built.Ground.Outbound);
        this.Shrines = new Shrines.ShrineService(
            built.Ground.Players, built.Hand.Reach, built.Field.Stillness, shrineRules, this.ShrineNews,
            new Shrines.ShrineBlessing(shrineRules, this.ShrineNews, built.Ground.ChunkWorld, built.Character.StatusEffects), built.Ground.Ticks);
        this.Harvest = new Props.HarvestRequests(
            built.Gate,
            built.Ground.Traits.IsBuildingForbidden,
            new Props.HarvestSwing(
                built.Hand.Reach, new Props.HarvestHand(built.Hand.Vehicles, built.Hand.Cadence, built.Hand.Stamina, built.Ground.Tables),
                built.Ground.ChunkWorld, built.Hand.PropBlow, built.Hand.PropNotice),
            built.Ground.Commands);
        this.ChunkDeltas = new Replication.Chunks.ChunkDeltaServer(
            built.Gate, built.Ground.ChunkWorld, built.Settlement.VillageSites, built.Settlement.Sites, built.Ground.DirtyChunks, built.Ground.ChunkReach,
            new Replication.Chunks.ChunkRefusalLog(built.Ground.Logger, built.Ground.Clock, built.Dependencies.TickRate));
    }

    internal WorldAdminService Admin { get; }

    internal AdminReads AdminReads { get; }

    internal Replication.Chunks.ChunkDeltaServer ChunkDeltas { get; }

    internal CreativeFlight CreativeFlight { get; }

    internal CreativeHand CreativeHand { get; }

    internal CreativeModes CreativeModes { get; }

    internal Enchanting.SelfMendingGear Mending { get; }

    internal Inventory.Slots.HotbarSelection HotbarSelection { get; }

    internal Inventory.Slots.SlotArrangement SlotArrangement { get; }

    internal Inventory.Slots.ItemDrop ItemDrop { get; }

    internal Inventory.Forge.CraftWork CraftWork { get; }

    internal Inventory.Forge.EnhanceWork EnhanceWork { get; }

    internal Inventory.Forge.RepairWork RepairWork { get; }

    internal Enchanting.EnchantWork EnchantWork { get; }

    internal Sockets.SocketWork SocketWork { get; }

    internal Sockets.DrillWork DrillWork { get; }

    internal Props.HarvestRequests Harvest { get; }

    internal Shrines.ShrineNews ShrineNews { get; }

    internal Shrines.ShrineService Shrines { get; }
}
