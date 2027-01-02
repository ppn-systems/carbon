// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Underworld;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Construction.Doors;
using Carbon.Application.World.Construction.Jobs;
using Carbon.Application.World.Construction.Materials;
using Carbon.Application.World.Construction.Placement;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes what is built on the ground of one world, after the raid's grounds, the plots and the chests it tells.</summary>
internal sealed class BuildingParts
{
    public BuildingParts(WorldBlueprint built)
    {
        float tileSize = built.Dependencies.TileSize;
        BuildingGrid buildings = built.Ground.ChunkWorld.Buildings;
        this.Engine = WorldConstruction.Engine(
            built.Ground.ChunkWorld, built.Dependencies.StructureCatalog, built.Ground.BuildRights.Table, built.Ground.Occupancy.IsLivingEntityOnTile);

        ConstructionFeed feed = new(this.Engine, built.Ground.ChunkWorld, built.Ground.Outbound, built.Ground.DirtyChunks.Keys, built.Ground.Area.AppendTileRecipients);
        StructureCompletion completion = new(built.Station.ChestWindows, this.Engine.Records, built.Ground.Players, built.Character.AchievementRecorder, built.Character.QuestGoals);
        PieceChanges changes = new(feed, built.Station.ChestSpill, built.Station.FurnaceSpill, completion, built.Field.Fields?.Built);

        BuildActors actors = new(built.Ground.Simulation, built.Ground.Tables, tileSize, built.Ground.Traits.IsBuildingForbidden);
        BuildTools tools = new(this.Engine, built.Ground.Tables);
        MaterialDrops drops = new(built.Creature.GroundLoot, built.Ground.Tables, tileSize);
        BuildOrders orders = this.Orders = new BuildOrders(this.Engine, feed, built.Ground.Players);
        BuildPauses pauses = new(built.Ground.Outbound);
        PlacementGates gates = new(built.Settlement.Defence, this.Engine.Catalog, built.Field.PlotGate);

        this.Creative = new CreativeBuilding(this.Engine, gates, built.Settlement.Defence, orders, changes);
        OrderPlacement orderPlacement = new(this.Engine.Sites, this.Engine.SiteBook, gates, orders, feed, changes);
        PlayerMaterialSource materials = new(
            built.Ground.Tables, built.Ground.Simulation, built.Creature.GroundLoot, built.Ground.BagReplicator, built.Character.Changes, built.Station.NearbyGoods, built.Character.BagLocks);
        FrameJob frames = new(this.Engine, built.Settlement.Defence, new SiteSupply(this.Engine.Sites, tools, drops, changes), orders, pauses, feed, changes);
        JobWork jobs = new(frames, new TakeDownJob(this.Engine.Upkeep, buildings, orders, feed, changes), new RepairJob(this.Engine.Upkeep, orders, changes));
        this.Jobs = new BuildJobSteps(built.Ground.Players, actors, built.Hand.Stamina, materials, jobs, orders, this.Engine.Catalog);

        this.Strikes = new StructureStrikes(this.Engine.Rights, this.Engine.Authority, new RaidGroundStrikes(built.Settlement.Defence, buildings, this.Engine.Raids), drops, changes, buildings);
        if (built.Outpost.Garrisons is { } garrisons)
        {
            garrisons.Strikes = this.Strikes;
        }

        if (built.Outpost.Spoils is { } spoils)
        {
            spoils.Changes = changes;
        }

        this.Restoration = new RuinRestoration(this.Engine.Raids, this.Engine.Catalog, changes);
        this.PropSwing = new PropSwing(
            built.Ground.Simulation, built.Hand.SwingTarget, built.Hand.PropBlow, built.Hand.PropNotice,
            new StructureBlowService(actors, this.Strikes, buildings, built.Ground.Tables, built.Ground.Outbound, built.Outpost.Banners));

        AutoDoors automatic = new(buildings, this.Engine.Records, built.Ground.BuildRights.Table, this.Engine.Catalog, tileSize);
        this.Doorways = new Doorways(built.Ground.ChunkWorld, automatic, changes);
        this.DoorRound = new DoorRound(
            built.Ground.Players, built.Ground.Simulation, automatic, built.Ground.Occupancy, built.Creature.LyingLoot, changes, tileSize);

        ArrivalGround arrivalGround = new(
            built.Dependencies.WorldKind == WorldKind.Overworld ? TileSpace.TileOf(built.Ground.ChunkWorld.SpawnWorldPosition, tileSize) : null,
            built.Ground.Generator.Caves,
            built.Ground.Generator as IDeepShaftSites,
            !built.Ground.Traits.IsDeep,
            this.Engine.Catalog,
            built.Dependencies.ClosedArrivalGround);

        this.Saplings = new SaplingPlanting(
            built.Hand.Reach, arrivalGround, built.Ground.Tables, built.Hand.Trees, built.Hand.PropNotice, built.Ground.BagReplicator, built.Character.Changes);
        BuilderLookup builders = new(built.Ground.Players, actors, built.Hand.Reach);
        Placing placing = new(new ReservedGround(built.Environment.BossGround, arrivalGround), this.Creative, orderPlacement, materials);
        this.Placements = new PlacementRequests(built.Gate, builders, built.Hand.Reach, tools, placing, pauses, built.Ground.ChunkWorld);
        this.HandPlacement = new HandPlacement(actors, built.Hand.Reach, this.Saplings, placing, pauses);
        UpkeepOrders upkeep = new(this.Engine, buildings, built.Settlement.Defence, orders, feed, changes, built.Dependencies.TickRate);
        this.Structures = new StructureRequests(
            built.Gate, builders, upkeep, this.Creative, new NoRoofMarks(this.Engine.Rights, buildings, changes), materials, built.Ground.ChunkWorld);
        this.DoorRequests = new DoorRequests(built.Gate, built.Hand.Reach, this.Doorways);
    }

    internal CreativeBuilding Creative { get; }

    internal DoorRequests DoorRequests { get; }

    internal DoorRound DoorRound { get; }

    internal Doorways Doorways { get; }

    internal ConstructionEngine Engine { get; }

    internal HandPlacement HandPlacement { get; }

    internal BuildJobSteps Jobs { get; }

    internal BuildOrders Orders { get; }

    internal PlacementRequests Placements { get; }

    internal PropSwing PropSwing { get; }

    internal RuinRestoration Restoration { get; }

    internal SaplingPlanting Saplings { get; }

    internal StructureRequests Structures { get; }

    internal StructureStrikes Strikes { get; }
}
