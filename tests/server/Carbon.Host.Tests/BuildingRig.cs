// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Construction.Jobs;
using Carbon.Application.World.Construction.Materials;
using Carbon.Application.World.Construction.Placement;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Persistence.WorldState;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.SeaPlaces;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>What is built on a bare chunk world, wired as the world wires it, with no players, plots or quests.</summary>
internal sealed class BuildingRig
{
    public BuildingRig(
        ChunkWorld2D chunks,
        WorldSimulation simulation,
        WorldTables tables,
        float tileSize,
        OutboundTickBuffer? outbound = null,
        HashSet<long>? dirtyChunks = null,
        GroundLootRig? loot = null)
    {
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        BuildPermissionTable permissions = new();
        this.Outbound = outbound ?? new OutboundTickBuffer();
        this.DirtyChunks = dirtyChunks ?? [];
        this.Engine = WorldConstruction.Engine(chunks, catalog, permissions, static (_, _) => false);

        IWorldClock clock = TestClock.At(100UL);
        loot ??= new GroundLootRig(simulation, tables, new NetworkIds(50_000UL), clock);
        this.Loot = loot.Book;
        this.GroundLoot = loot.Drops;

        ConstructionFeed feed = new(this.Engine, chunks, this.Outbound, this.DirtyChunks, static (_, _) => (0, 1));
        PlayerRegistry players = new();
        ChestHalvesReader halves = new(chunks);
        ChestAccess access = new(
            new LivingPlayers(players, simulation), chunks, permissions, halves,
            [new CryptBossLock(simulation, [], tileSize, WorldLayers.Monster), new SeaChestLock(halves, tables, new ManualClock())], string.Empty);
        // Nobody is in the registry, so no chest is ever opened and no deed told.
        ChestWindows windows = new(players, access, halves, this.Outbound, new SeaChestOpenings(halves, null!));
        ChestContents contents = new(chunks, halves, windows, static (_, _) => { });
        ChestSpill chests = new(contents, windows, halves, loot.Drops, tileSize);
        DirtyChunks unsaved = new();
        WorldPersistenceFlusher flusher = new(
            new ChunkRows(chunks, TestWorld.EphemeralDatabase.ChunkDeltas, unsaved, "test"),
            new CharacterRows(TestWorld.EphemeralDatabase.Characters, new CharacterWriteLedger()),
            new WorldRowsSaver(TestWorld.EphemeralDatabase.WorldRows, new CharacterWriteLedger(), "test", null, players), "test", null);
        FurnaceSpill furnaces = new(new FurnaceTiles(chunks), chunks, loot.Drops, tileSize, unsaved);

        // Nobody is in the registry, so no deed and no quest goal is ever told.
        StructureCompletion completion = new(windows, this.Engine.Records, players, null!, null!);
        PieceChanges changes = new(feed, chests, furnaces, completion, plots: null);

        this.Actors = new BuildActors(simulation, tables, tileSize, isForbidden: false);
        BuildOrders orders = new(this.Engine, feed, players);
        DefenceGrounds grounds = new(chunks, permissions, static (_, _) => { }, catalog.Rules.Defence);
        PlacementGates gates = new(grounds, catalog, static (_, _, _, _) => BuildOutcomeCode.Ok);
        MaterialDrops drops = new(loot.Drops, tables, tileSize);
        this.Creative = new CreativeBuilding(this.Engine, gates, grounds, orders, changes);
        this.Orders = new OrderPlacement(this.Engine.Sites, this.Engine.SiteBook, gates, orders, feed, changes);
        this.Strikes = new StructureStrikes(this.Engine.Rights, this.Engine.Authority, new RaidGroundStrikes(grounds, chunks.Buildings, this.Engine.Raids), drops, changes, chunks.Buildings);
        FrameJob frames = new(
            this.Engine, grounds, new SiteSupply(this.Engine.Sites, new BuildTools(this.Engine, tables), drops, changes), orders, new BuildPauses(this.Outbound), feed, changes);
        this.Blows = new StructureBlowService(this.Actors, this.Strikes, chunks.Buildings, tables, this.Outbound, banners: null);
        this.Jobs = new JobWork(frames, new TakeDownJob(this.Engine.Upkeep, chunks.Buildings, orders, feed, changes), new RepairJob(this.Engine.Upkeep, orders, changes));
    }

    public BuildActors Actors { get; }

    public StructureBlowService Blows { get; }

    public CreativeBuilding Creative { get; }

    public HashSet<long> DirtyChunks { get; }

    public ConstructionEngine Engine { get; }

    public GroundLootService GroundLoot { get; }

    public JobWork Jobs { get; }

    public GroundLootBook Loot { get; }

    public OrderPlacement Orders { get; }

    public OutboundTickBuffer Outbound { get; }

    public StructureStrikes Strikes { get; }

    /// <summary>A player with an empty bag, standing on the tile, in no registry.</summary>
    public static PlayerState Builder(WorldSimulation simulation, ulong connectionId, int tileX, int tileY, float tileSize)
    {
        ConnectedPlayerSession session = new(connectionId, Guid.NewGuid(), Guid.NewGuid(), "Builder", 900UL, 0, 0);
        CharacterRecord character = new(
            session.CharacterId, session.AccountId, "Builder", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
        return new PlayerState(
            session, simulation.SpawnNetworkEntity(900UL, new Vector2((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize), 7f), character,
            new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
    }
}
