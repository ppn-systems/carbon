// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Application.World.Smelting;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Smelting;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Furnaces through the authoritative world (ADR-053): players load a furnace through queued transfers, the world tick
/// smelts it whether or not anyone is near, the lit state replicates as the structure's door state, and the contents are
/// saved with the chunk. Copper ore smelts 1 → 1 ingot in 5 s (150 ticks at 30 Hz) on 1 fuel unit; one coal burns for 8 units.
/// </summary>
public sealed class FurnaceWorldTests
{
    private const ulong Conn = 733UL;
    private const ushort OreSlot = 9;
    private const ushort CoalSlot = 10;
    private const int CopperTicks = 5 * 30;
    private const int SweepEvery = FurnaceRound.SweepIntervalTicks;

    [Fact]
    public async Task Furnace_KeepsSmeltingWhilePlayerAway()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ore: 3, coal: 1).ConfigureAwait(true);

        (await f.RunAsync(f.World.Smelting.SubmitFurnaceOpenAsync(Conn, f.FurnaceX, f.FurnaceY, open: true)).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(FurnaceSlot.Input, OreSlot, f.CopperOre).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(FurnaceSlot.Fuel, CoalSlot, f.Coal).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Sink.FurnaceStatuses.Should().NotBeEmpty("the open window gets the furnace state");

        f.Step(2);
        f.Structure().DoorState.Should().Be(DoorState.Open, "a smelting furnace is lit for everyone near it");

        f.World.LeaveWorld(Conn).Should().BeTrue("the player logs off with the furnace burning");
        f.Step(3 * CopperTicks);

        FurnaceState furnace = f.Furnace();
        furnace.OutputItemId.Should().Be((ushort)f.CopperIngot);
        furnace.OutputCount.Should().Be(3, "three ore smelt into three ingots with nobody near");
        furnace.InputCount.Should().Be(0);
        f.World.BurningFurnaces.Count.Should().Be(0, "an empty furnace leaves the active set");
        f.Structure().DoorState.Should().Be(DoorState.Closed, "a furnace with nothing left to smelt goes out");
    }

    [Fact]
    public async Task Furnace_TransferRules_OnlyOreInInputOnlyFuelInFuelAndTakeToBag()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ore: 2, coal: 1).ConfigureAwait(true);

        (await f.PutAsync(FurnaceSlot.Fuel, OreSlot, f.CopperOre).ConfigureAwait(true)).Should().Be(OpStatus.Conflict, "ore is no fuel");
        (await f.PutAsync(FurnaceSlot.Output, OreSlot, f.CopperOre).ConfigureAwait(true)).Should().Be(OpStatus.Conflict, "nothing goes into the output");
        (await f.PutAsync(FurnaceSlot.Input, CoalSlot, f.Coal).ConfigureAwait(true)).Should().Be(OpStatus.Conflict, "coal is not smeltable");
        f.Furnace().IsEmpty.Should().BeTrue("refused transfers move nothing");

        (await f.PutAsync(FurnaceSlot.Input, OreSlot, f.CopperOre).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(FurnaceSlot.Fuel, CoalSlot, f.Coal).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Count(f.CopperOre).Should().Be(0, "the ore left the bag");
        f.Step((2 * CopperTicks) + 2);
        f.Furnace().OutputCount.Should().Be(2);

        (await f.RunAsync(f.World.Smelting.SubmitFurnaceTransferAsync(Conn, f.FurnaceX, f.FurnaceY, FurnaceSlot.Output, new SlotTransfer(Take: true, BagSlot: 0, Quantity: 0, ExpectedItemId: (ushort)f.CopperIngot))).ConfigureAwait(true))
            .Should().Be(OpStatus.Ok);
        f.Count(f.CopperIngot).Should().Be(2, "both ingots went into the bag");
        f.Furnace().OutputCount.Should().Be(0);

        f.World.LeaveWorld(Conn).Should().BeTrue();
        (await f.RunAsync(f.World.Smelting.SubmitFurnaceOpenAsync(Conn, f.FurnaceX, f.FurnaceY, open: true)).ConfigureAwait(true))
            .Should().Be(OpStatus.Forbidden, "only a player in the world can open a furnace");
    }

    [Fact]
    public async Task Furnace_AnotherOrePutInTheTickThatTookTheFirst_DoesNotInheritItsSmelt()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint plank = f.Economy.Items.ResolveId("wood_plank");
        uint starfall = f.Economy.Items.ResolveId("starfall_ore");
        await f.EnterAsync(ore: 1, coal: 0, (CoalSlot, plank, 1), (11, starfall, 1)).ConfigureAwait(true);
        (await f.PutAsync(FurnaceSlot.Input, OreSlot, f.CopperOre).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(FurnaceSlot.Fuel, CoalSlot, plank).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Step(CopperTicks / 2);
        f.Furnace().IsSmelting.Should().BeTrue("the plank pays for the copper");

        ValueTask<WorldMutationOutcome> take = f.World.Smelting.SubmitFurnaceTransferAsync(
            Conn,
            f.FurnaceX,
            f.FurnaceY,
            FurnaceSlot.Input,
            new SlotTransfer(Take: true, BagSlot: 0, Quantity: 0, ExpectedItemId: (ushort)f.CopperOre));
        ValueTask<WorldMutationOutcome> put = f.World.Smelting.SubmitFurnaceTransferAsync(
            Conn,
            f.FurnaceX,
            f.FurnaceY,
            FurnaceSlot.Input,
            new SlotTransfer(Take: false, BagSlot: 11, Quantity: 0, ExpectedItemId: (ushort)starfall));
        f.World.StepFixedTick();
        (await take.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await put.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        FurnaceState furnace = f.Furnace();
        furnace.IsSmelting.Should().BeFalse("one unit of charge does not pay for an ore that costs four");
        furnace.ProgressTicks.Should().Be(0);
        furnace.FuelCharge.Should().Be(1, "the burned charge stays");
        f.Step(40 * 30);
        f.Furnace().OutputCount.Should().Be(0);
        f.Furnace().InputCount.Should().Be(1);
        f.Structure().DoorState.Should().Be(DoorState.Closed);
    }

    [Fact]
    public async Task Furnace_ContentsSurviveASaveAndRestart()
    {
        using TestDatabase database = TestDatabase.Create();
        (int x, int y, uint ingot) = await RunFirstServerAsync(database).ConfigureAwait(true);

        using Fixture second = await Fixture.CreateAsync(database, placeFurnace: false).ConfigureAwait(true);
        second.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        delta!.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out FurnaceState loaded).Should().BeTrue("the furnace contents were saved with the chunk");
        loaded.OutputItemId.Should().Be((ushort)ingot);
        loaded.OutputCount.Should().Be(1);
        loaded.InputCount.Should().Be(1, "the second ingot's ore was still in the furnace");
        second.World.BurningFurnaces.Count.Should().Be(1, "a furnace saved mid-smelt carries on after the restart");

        for (int i = 0; i < CopperTicks + 1; i++)
        {
            second.World.StepFixedTick();
        }

        second.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out delta).Should().BeTrue();
        delta!.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out FurnaceState finished).Should().BeTrue();
        finished.OutputCount.Should().Be(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Furnace_BecomingActiveMidSmelt_IsLit(bool builtAgainAfterABattle)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        FurnaceState midSmelt = new()
        {
            InputItemId = (ushort)f.CopperOre,
            InputCount = 1,
            FuelCharge = 8,
            FuelChargeMax = 8,
            IsSmelting = true,
            ProgressTicks = 10,
        };

        if (builtAgainAfterABattle)
        {
            f.World.FurnaceRebuild.RestoreLocked(f.FurnaceX, f.FurnaceY, in midSmelt);
        }
        else
        {
            f.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(f.FurnaceX), Chunk2D.ToChunkCoord(f.FurnaceY), out ChunkDelta? delta).Should().BeTrue();
            delta!.Contents.SetFurnace(Chunk2D.ToLocalCoord(f.FurnaceX), Chunk2D.ToLocalCoord(f.FurnaceY), in midSmelt);
            f.World.FurnaceRebuild.RebuildLocked();
        }

        f.Step(2);

        f.Structure().DoorState.Should().Be(DoorState.Open);
    }

    [Fact]
    public async Task Furnace_ActiveTick_AllocatesNothing()
    {
        using Fixture f = await Fixture.CreateAsync(placeFurnace: false).ConfigureAwait(true);
        const int Furnaces = 64;
        for (int i = 0; i < Furnaces; i++)
        {
            int x = f.SpawnX + (i % 8) - 4;
            int y = f.SpawnY + 6 + (i / 8);
            f.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.Furnace);
            f.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
            FurnaceState loaded = new() { InputItemId = (ushort)f.CopperOre, InputCount = 99, FuelItemId = (ushort)f.Coal, FuelCount = 99 };
            delta!.Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in loaded);
        }

        f.World.FurnaceRebuild.RebuildLocked();
        f.World.BurningFurnaces.Count.Should().Be(Furnaces);
        ulong tick = 1;

        // Warm-up lights every furnace and completes a smelt; the measured window spans more smelts.
        AllocationResult window = AllocationProbe.Measure(2 * CopperTicks, warmupIterations: CopperTicks + 5, _ => f.World.FurnaceRound.TickLocked(tick++));

        window.Bytes.Should().Be(0, $"the furnace tick runs on the world tick ({window})");
        f.World.BurningFurnaces.Count.Should().Be(Furnaces, "every furnace still has ore and coal");
    }

    private static async Task<(int X, int Y, uint Ingot)> RunFirstServerAsync(TestDatabase database)
    {
        using Fixture first = await Fixture.CreateAsync(database).ConfigureAwait(true);
        await first.EnterAsync(ore: 2, coal: 1).ConfigureAwait(true);
        (await first.PutAsync(FurnaceSlot.Input, OreSlot, first.CopperOre).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await first.PutAsync(FurnaceSlot.Fuel, CoalSlot, first.Coal).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        first.Step(CopperTicks + 10);
        first.Furnace().OutputCount.Should().Be(1);
        await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        return (first.FurnaceX, first.FurnaceY, first.CopperIngot);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Furnace_BrokenWhileOpen_TellsTheViewerItIsGone(bool stocked)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ore: 4, coal: 0).ConfigureAwait(true);
        (await f.RunAsync(f.World.Smelting.SubmitFurnaceOpenAsync(Conn, f.FurnaceX, f.FurnaceY, open: true)).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        if (stocked)
        {
            (await f.PutAsync(FurnaceSlot.Input, OreSlot, f.CopperOre).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        }

        f.Sink.FurnaceStatuses.Clear();
        f.World.Chunks.Buildings.TryDemolishStructure(f.FurnaceX, f.FurnaceY).Should().BeTrue();
        f.Step(FurnaceRound.SweepIntervalTicks + 1);

        (ulong connection, FurnaceStatusSnapshot status) = f.Sink.FurnaceStatuses.Should().ContainSingle().Subject;
        connection.Should().Be(Conn);
        status.Status.Should().Be(OpStatus.NotFound);
        (status.TileX, status.TileY).Should().Be((f.FurnaceX, f.FurnaceY));
    }

    [Fact]
    public async Task Furnace_TornDown_SpillsAtOnceSoThatANewOneOnItsTileStartsEmpty()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ore: 4, coal: 0).ConfigureAwait(true);
        (await f.PutAsync(FurnaceSlot.Input, OreSlot, f.CopperOre).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.World.DamageStructureFromMonster(f.FurnaceX, f.FurnaceY, 1_000_000f).Should().Be(BuildOutcomeCode.Ok);
        f.Furnace().IsEmpty.Should().BeTrue("what it held is on the ground, not kept for the tile");
        f.World.Chunks.Buildings.ForcePlaceStructure(f.FurnaceX, f.FurnaceY, StructureKind.Furnace);
        f.Step(SweepEvery + 1);

        f.Furnace().IsEmpty.Should().BeTrue();
        f.Sink.Spawns.Should().Contain(
            s => s.Snapshot.Kind == EntityKind.LootDrop && s.Snapshot.ArchetypeId == (ushort)f.CopperOre, "the ore was spilled");
    }

    [Fact]
    public async Task Furnace_Move_MarksTheBagAfterTheStoreTheFlameAndTheSlots_AndBeforeTheViewerAndTheStatus()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ore: 0, coal: 0).ConfigureAwait(true);
        AuthoritativeWorld world = f.World;
        FurnaceState midSmelt = new()
        {
            InputItemId = (ushort)f.CopperOre,
            InputCount = 1,
            OutputItemId = (ushort)f.CopperIngot,
            OutputCount = 2,
            FuelCharge = 8,
            FuelChargeMax = 8,
            IsSmelting = true,
            ProgressTicks = 10,
        };
        world.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(f.FurnaceX), Chunk2D.ToChunkCoord(f.FurnaceY), out ChunkDelta? delta).Should().BeTrue();
        delta!.Contents.SetFurnace(Chunk2D.ToLocalCoord(f.FurnaceX), Chunk2D.ToLocalCoord(f.FurnaceY), in midSmelt);

        OutboundTickBuffer outbound = world.Features.Outbound;
        FurnaceMoveProbe probe = FurnaceMoveProbe.Over(world, outbound, f.FurnaceX, f.FurnaceY);
        lock (world.Gate)
        {
            OutboundBatch staged = outbound.Pending;
            int slots = staged.SlotChanges.Count;
            int lights = staged.StructureChanges.Count;
            int statuses = staged.FurnaceStatuses.Count;

            OpStatus status = probe.Hand.TransferLocked(
                Conn,
                f.FurnaceX,
                f.FurnaceY,
                FurnaceSlot.Output,
                new SlotTransfer(Take: true, BagSlot: 0, Quantity: 0, ExpectedItemId: (ushort)f.CopperIngot));

            status.Should().Be(OpStatus.Ok);
            probe.Marks.Should().Be(1);
            probe.StoredOutput.Should().Be(0, "the store stands before the save mark");
            probe.Burned.Should().BeTrue("the burning flag stands before the save mark");
            probe.Door.Should().Be(DoorState.Open, "the light stands before the save mark");
            probe.SlotsStaged.Should().BeGreaterThan(slots, "the bag slots stand before the save mark");
            probe.StatusesAtMark.Should().Be(statuses, "the viewer and the status come after the save mark");
            staged.StructureChanges.Count.Should().BeGreaterThan(lights);
            staged.FurnaceStatuses.Count.Should().Be(statuses + 1, "the viewer is set before the status is made");
        }
    }

    /// <summary>A second hand over the parts of the world, whose save mark writes down what stands at that moment.</summary>
    private sealed class FurnaceMoveProbe
    {
        private FurnaceMoveProbe()
        {
        }

        public FurnaceHand Hand { get; private set; } = null!;

        public int Marks { get; private set; }

        public ushort StoredOutput { get; private set; }

        public bool Burned { get; private set; }

        public DoorState Door { get; private set; }

        public int SlotsStaged { get; private set; }

        public int StatusesAtMark { get; private set; }

        public static FurnaceMoveProbe Over(AuthoritativeWorld world, OutboundTickBuffer outbound, int tileX, int tileY)
        {
            WorldFeatures parts = world.Features;
            FurnaceTiles tiles = new(world.Chunks);
            float tileSize = 32f;
            FurnaceReach reach = new(new LivingPlayers(world.Players, world.Simulation), world.Chunks, new BuildPermissionTable(), tiles);
            BurningFurnaces burning = new(world.Chunks, new AreaOfInterest(world.Players, world.Simulation, outbound, 1000f, tileSize), outbound, parts.DirtyChunks);
            WorldTables tables = parts.Tables;
            FurnaceWatchers watchers = new(reach, tiles, world.Players, burning, tables, outbound, 30);
            FurnaceSpill spill = new(tiles, world.Chunks, parts.GroundLoot, tileSize, parts.DirtyChunks);
            FurnaceMoveProbe probe = new();
            probe.Hand = new FurnaceHand(
                reach, spill, burning, new FurnaceChanges(watchers, parts.DirtyChunks), tables, new BagReplicator(outbound),
                _ => probe.Mark(world, burning, watchers, outbound, tileX, tileY));
            return probe;
        }

        private void Mark(
            AuthoritativeWorld world, BurningFurnaces burning, FurnaceWatchers watchers, OutboundTickBuffer outbound, int tileX, int tileY)
        {
            this.Marks++;
            world.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta).Should().BeTrue();
            _ = delta!.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out FurnaceState stored);
            this.StoredOutput = stored.OutputCount;
            this.Burned = burning.Burns(TileKey.Pack(tileX, tileY));
            _ = world.Chunks.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile);
            this.Door = tile.DoorState;
            this.SlotsStaged = outbound.Pending.SlotChanges.Count;

            // A viewer already set would be told here.
            watchers.Tell(tileX, tileY, in stored);
            this.StatusesAtMark = outbound.Pending.FurnaceStatuses.Count;
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly TestDatabase _database;
        private readonly bool _ownsDb;
        private readonly Guid _accountId = Guid.NewGuid();

        private Fixture(TestDatabase database, bool ownsDb, CarbonDatabase stores, GameEconomy economy)
        {
            _database = database;
            _ownsDb = ownsDb;
            this.Economy = economy;
            this.Characters = database.Characters;
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                ChunkDeltaStore = stores.ChunkDeltas,
                CharacterStore = this.Characters,
                WorldRows = stores.WorldRows,
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
        }

        public RecordingOutboundSink Sink { get; } = new();

        public GameEconomy Economy { get; }

        public CharacterStore Characters { get; }

        public AuthoritativeWorld World { get; }

        public int SpawnX => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);

        public int SpawnY => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);

        public int FurnaceX => this.SpawnX + 2;

        public int FurnaceY => this.SpawnY;

        public uint CopperOre => this.Economy.Items.ResolveId("copper_ore");

        public uint CopperIngot => this.Economy.Items.ResolveId("copper_ingot");

        public uint Coal => this.Economy.Items.ResolveId("coal");

        public static async Task<Fixture> CreateAsync(TestDatabase? database = null, bool placeFurnace = true)
        {
            bool owns = database is null;
            database ??= TestDatabase.Create();
            CarbonDatabase stores = database.Open();
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            Fixture fixture = new(database, owns, stores, economy);
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);
            if (placeFurnace)
            {
                fixture.World.Chunks.Buildings.ForcePlaceStructure(fixture.FurnaceX, fixture.FurnaceY, StructureKind.Furnace);
            }

            return fixture;
        }

        public async Task EnterAsync(int ore, int coal, params (int Slot, uint ItemId, int Count)[] more)
        {
            (await _database.Accounts.TryCreateAsync(new AccountRecord(_accountId, "smelter", "SMELTER", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true))
                .Should().BeTrue();
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(OreSlot, new ItemSlot(this.CopperOre, ore));
            bag.SetSlot(CoalSlot, new ItemSlot(this.Coal, coal));
            foreach ((int slot, uint itemId, int count) in more)
            {
                bag.SetSlot(slot, new ItemSlot(itemId, count));
            }

            CharacterRecord record = new(
                Guid.NewGuid(),
                _accountId,
                "Smelter",
                1,
                default,
                this.World.DefaultSpawnWorldPosition.X,
                this.World.DefaultSpawnWorldPosition.Y,
                100f,
                100f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                ManualClock.DefaultStart);
            (await this.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
            this.World.TryEnterWorld(Conn, record).Status.Should().Be(OpStatus.Ok);
            this.Step(4);
        }

        public Task<OpStatus> PutAsync(FurnaceSlot slot, ushort bagSlot, uint expected) =>
            this.RunAsync(this.World.Smelting.SubmitFurnaceTransferAsync(Conn, this.FurnaceX, this.FurnaceY, slot, new SlotTransfer(Take: false, BagSlot: bagSlot, Quantity: 0, ExpectedItemId: (ushort)expected)));

        public async Task<OpStatus> RunAsync(ValueTask<WorldMutationOutcome> pending)
        {
            this.World.StepFixedTick();
            return (await pending.ConfigureAwait(true)).Status;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public FurnaceState Furnace()
        {
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(this.FurnaceX), Chunk2D.ToChunkCoord(this.FurnaceY), out ChunkDelta? delta).Should().BeTrue();
            _ = delta!.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(this.FurnaceX), Chunk2D.ToLocalCoord(this.FurnaceY), out FurnaceState furnace);
            return furnace;
        }

        public StructureTile Structure()
        {
            this.World.Chunks.Buildings.TryGetStructure(this.FurnaceX, this.FurnaceY, out StructureTile tile).Should().BeTrue();
            return tile;
        }

        public int Count(uint itemId)
        {
            List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
            this.World.TryGetInventorySnapshot(Conn, slots).Should().BeTrue();
            int total = 0;
            foreach ((ushort _, ItemSlot slot) in slots)
            {
                if (slot.ItemId == itemId)
                {
                    total += slot.Quantity;
                }
            }

            return total;
        }

        public void Dispose()
        {
            if (_ownsDb)
            {
                _database.Dispose();
            }
        }
    }
}
