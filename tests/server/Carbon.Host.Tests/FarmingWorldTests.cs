// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.Sleep;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Weather;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Farming through a real world (ADR-103) against a clock the test moves.</summary>
public sealed partial class FarmingWorldTests
{
    private const ulong Owner = 81UL;
    private const ulong Other = 82UL;
    private const int WheatSeconds = 20 * 60;
    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(s_configDir);

    private static readonly GameEconomy s_treasureEconomy = GameEconomy.Load(ShippedDocuments.With(
        // Short distances keep the search for a site quick.
        ("treasure.json", File.ReadAllText(Path.Combine(s_configDir, "treasure.json"))
            .Replace("\"minDistanceTiles\": 300", "\"minDistanceTiles\": 30", StringComparison.Ordinal)
            .Replace("\"maxDistanceTiles\": 1200", "\"maxDistanceTiles\": 60", StringComparison.Ordinal))));

    [Fact]
    public async Task Growth_WithNobodyInTheWorld_CountsTheWateredTimeOnly()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot).Should().Be(OpStatus.Ok);
        await f.Restart().ConfigureAwait(true);

        f.Clock.Advance(TimeSpan.FromSeconds(WheatSeconds - 1));
        f.Grown(x, y).Should().Be(WheatSeconds - 1);
        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Invalid);
        f.Clock.Advance(TimeSpan.FromSeconds(1));
        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        f.Count("wheat").Should().BeInRange(2, 4);
        f.Count("wheat_seed").Should().BeInRange(63 + 1, 63 + 2);
    }

    [Fact]
    public void Growth_WhenTheSoilDriesOut_StopsAndTheCropLives()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithPumpkin();
        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot).Should().Be(OpStatus.Ok);

        f.Clock.Advance(TimeSpan.FromDays(3));

        f.Grown(x, y).Should().Be(30 * 60, "one watering lasts 30 minutes");
        f.Sync(Owner, x, y).Crop.Should().Be(CropKind.Pumpkin);
    }

    [Fact]
    public void Growth_OverANightSlept_IsTheSameStageOnServerAndClient()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot).Should().Be(OpStatus.Ok);
        int before = f.Grown(x, y);

        f.World.Features.NightSlept.Pass(new PassedTime(275L, TestWorld.TickRate));
        f.World.StepFixedTick();

        f.Grown(x, y).Should().Be(before + 275, "no real time passed: the night alone grew it");
        f.Sync(Owner, x, y).Grown.Should().Be(before + 275, "the client is told what the server holds");
    }

    [Fact]
    public void Growth_WithoutWater_DoesNotStart()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();

        f.Clock.Advance(TimeSpan.FromHours(2));

        f.Grown(x, y).Should().Be(0);
    }

    [Fact]
    public void Rain_WatersOpenPlotsAndNotRoofedOnes()
    {
        Fixture open = new(weather: true);
        open.Clock.Now = open.StartOfRain();
        (int x, int y) = open.PlotWithPumpkin();
        open.Clock.Advance(TimeSpan.FromSeconds(open.Weather.PeriodSeconds / 2));
        open.Grown(x, y).Should().Be(open.Weather.PeriodSeconds / 2);

        CropGrowth.GrownAt(0, 0, 0, 600, 1200, roofed: true, 300, _ => true).Should().Be(0);
        CropGrowth.GrownAt(0, 0, 0, 600, 1200, roofed: false, 300, _ => true).Should().Be(600);
    }

    [Fact]
    public async Task Restart_WithBothKindsOfRows_KeepsEveryPlot()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot).Should().Be(OpStatus.Ok);
        f.Clock.Advance(TimeSpan.FromMinutes(5));

        await f.Restart().ConfigureAwait(true);

        f.Grown(x, y).Should().Be(5 * 60);
        f.Sync(Owner, x, y).Crop.Should().Be(CropKind.Wheat);
    }

    [Fact]
    public async Task Store_SavesLoadsAndDeletesAPlotWithItsChunkAndCharacter()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        Fixture f = new(stores: stores);
        (int x, int y) = f.PlotWithWheat();
        await f.Flush().ConfigureAwait(true);

        (await stores.FarmPlots.LoadAsync(f.World.WorldId).ConfigureAwait(true)).Should().ContainSingle(p => p.TileX == x && p.TileY == y && p.Crop == (byte)CropKind.Wheat);
        await f.Restart().ConfigureAwait(true);
        f.Sync(Owner, x, y).Crop.Should().Be(CropKind.Wheat);

        f.Demolish(x, y);
        await f.Flush().ConfigureAwait(true);
        (await stores.FarmPlots.LoadAsync(f.World.WorldId).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Fact]
    public async Task Limit_WithSixtyFivePlotsAskedForOnOneTick_BuildsSixtyFour()
    {
        Fixture f = new(creative: true);
        List<Task<WorldMutationOutcome>> builds = [];
        for (int i = 0; i < 65; i++)
        {
            (int dx, int dy) = ((i % 13) - 6, (i / 13) - 2);
            f.MoveTo(Owner, f.StandX + dx, f.StandY + dy);
            builds.Add(f.World.SubmitPlaceStructureAsync(Owner, f.StandX + dx, f.StandY + dy, StructureKind.FarmPlot).AsTask());
            f.World.StepFixedTick();
        }

        WorldMutationOutcome[] outcomes = await Task.WhenAll(builds).ConfigureAwait(true);

        outcomes.Count(o => o.Status == OpStatus.Ok).Should().Be(64);
    }

    [Fact]
    public async Task Limit_WithConcurrentBuilds_HoldsAtTheConfiguredNumber()
    {
        Fixture f = new(creative: true, plotLimit: 3);
        List<Task<WorldMutationOutcome>> builds = [];
        for (int i = 0; i < 5; i++)
        {
            builds.Add(f.World.SubmitPlaceStructureAsync(Owner, f.StandX - 2 + i, f.StandY + 1, StructureKind.FarmPlot).AsTask());
        }

        f.World.StepFixedTick();
        WorldMutationOutcome[] outcomes = await Task.WhenAll(builds).ConfigureAwait(true);

        outcomes.Count(o => o.Status == OpStatus.Ok).Should().Be(3);
    }

    [Fact]
    public void Build_OnGroundThatIsNotFarmland_IsRefused()
    {
        Fixture f = new(creative: true);
        f.SetTile(f.StandX + 1, f.StandY + 1, BiomeKind.BeachSand);

        f.World.TryPlaceStructure(Owner, f.StandX + 1, f.StandY + 1, StructureKind.FarmPlot).Status.Should().NotBe(OpStatus.Ok);
    }

    [Fact]
    public void Actions_ByAStranger_AreForbiddenUntilTheOwnerGrantsThem()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();

        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot, Other).Should().Be(OpStatus.Forbidden);
        f.Act(FarmActionKind.Clear, x, y, Fixture.HoeSlot, Other).Should().Be(OpStatus.Forbidden);

        f.World.TryUpdateBuildPermission(Owner, "Other", allow: true).Should().Be(OpStatus.Ok);
        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot, Other).Should().Be(OpStatus.Ok);
        f.Act(FarmActionKind.Clear, x, y, Fixture.HoeSlot, Other).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task Harvest_AskedForTwiceOnOneTick_PaysOnce()
    {
        Fixture f = new();
        (int x, int y) = f.RipeWheat();
        f.World.TrySelectHotbarSlot(Owner, Fixture.EmptySlot);

        ValueTask<WorldMutationOutcome> first = f.World.SubmitFarmActionAsync(Owner, FarmActionKind.Harvest, x, y);
        ValueTask<WorldMutationOutcome> second = f.World.SubmitFarmActionAsync(Owner, FarmActionKind.Harvest, x, y);
        f.World.StepFixedTick();

        (await first.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await second.ConfigureAwait(true)).Status.Should().NotBe(OpStatus.Ok);
        f.Count("wheat").Should().BeInRange(2, 4);
    }

    [Fact]
    public void Harvest_WithAFullBag_LeavesTheCropStanding()
    {
        Fixture f = new();
        (int x, int y) = f.RipeWheat();
        InventoryContainer bag = f.State(Owner).Inventory;
        uint wood = s_economy.ItemRules.ItemCatalog.ResolveId("wood_log");
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (bag.GetSlot(i).IsEmpty)
            {
                bag.SetSlot(i, new ItemSlot(wood, 99));
            }
        }

        f.Act(FarmActionKind.Harvest, x, y, Fixture.CanSlot).Should().Be(OpStatus.InventoryFull);

        f.Count("wheat").Should().Be(0);
        f.Sync(Owner, x, y).Grown.Should().Be(WheatSeconds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Harvest_MarksTheBagForSaving_OnlyWhenItGivesSomething(bool fullBag)
    {
        Fixture f = new();
        (int x, int y) = f.RipeWheat();
        InventoryContainer bag = f.State(Owner).Inventory;
        for (int i = 0; fullBag && i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (bag.GetSlot(i).IsEmpty)
            {
                bag.SetSlot(i, new ItemSlot(StarterGameCatalog.WoodLog, 99));
            }
        }

        f.State(Owner).IsInventoryDirty = false;

        // The harvest save needs the world lock to read the bag, so it cannot clear the mark before it is read here.
        lock (f.World.Gate)
        {
            f.Act(FarmActionKind.Harvest, x, y, Fixture.CanSlot).Should().Be(fullBag ? OpStatus.InventoryFull : OpStatus.Ok);

            f.State(Owner).IsInventoryDirty.Should().Be(!fullBag);
        }
    }

    [Theory]
    [InlineData(2, "Ok slots[0:408x63 1:406x1 0:408x64 34:126x2] gold 0 diamonds 0 wallet 0 bag marked")]
    [InlineData(1, "Ok slots[0:408x63 1:406x1 0:408x64 35:126x2] gold 0 diamonds 0 wallet 0 bag marked")]
    [InlineData(0, "InventoryFull slots[0:408x63 1:406x1] gold 0 diamonds 0 wallet 0 bag unmarked")]
    [InlineData(-1, "Forbidden slots[0:408x63 1:406x1] gold 0 diamonds 0 wallet 0 bag unmarked")]
    public void Harvest_Table(int free, string expected)
    {
        Fixture f = new(fixedIds: true);
        (int x, int y) = f.RipeWheat();
        if (free < 0)
        {
            PaymentPicture.Lock(f.World, f.State(Owner));
        }
        else
        {
            PaymentPicture.LeaveFree(f.State(Owner), free);
        }

        PaymentPicture picture = PaymentPicture.Take(f.State(Owner), f.Sink);

        // A harvest starts its save on another thread, which clears the mark; the world lock keeps it out until the read.
        lock (f.World.Gate)
        {
            OpStatus status = f.Act(FarmActionKind.Harvest, x, y, Fixture.CanSlot);
            f.World.StepFixedTick();

            $"{status} {picture.Read()}".Should().Be(expected);
        }
    }

    [Fact]
    public async Task Demolish_RemovesTheRecordInTheSameSave()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        await f.Flush().ConfigureAwait(true);
        f.Store.Rows.Should().ContainKey((x, y));

        f.Demolish(x, y);
        await f.Flush().ConfigureAwait(true);

        f.Store.Rows.Should().BeEmpty();
        f.Store.Commits[^1].Removed.Should().Contain((x, y));
        f.Store.Commits[^1].Chunks.Should().NotBeEmpty();
    }

    [Fact]
    public async Task FailedSave_WritesNothingElseAndIsRetried()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Store.Fails = true;

        Func<Task> flush = f.Flush;
        await flush.Should().ThrowAsync<Exception>().ConfigureAwait(true);
        await f.Chunks.DidNotReceiveWithAnyArgs().SaveBatchAsync(default!, default).ConfigureAwait(true);
        await f.Characters.DidNotReceiveWithAnyArgs().SaveBatchAsync(default!, default).ConfigureAwait(true);

        f.Store.Fails = false;
        await f.Flush().ConfigureAwait(true);

        f.Store.Rows.Should().ContainKey((x, y));
        f.Store.Commits[^1].Characters.Should().NotBeEmpty("the bag that paid the seed is saved with the plot");
        f.Store.Commits[^1].Chunks.Should().NotBeEmpty("the structure is saved with the plot");
    }

    [Fact]
    public void Sync_ForAPlayerWhoArrivesLater_CarriesTheCrop()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.World.LeaveWorld(Other).Should().BeTrue();
        f.Enter(Other, "Late", 1, creative: false);

        f.Sync(Other, x, y).Crop.Should().Be(CropKind.Wheat);
    }

    [Fact]
    public async Task Harvest_StartsASaveAtOnce()
    {
        Fixture f = new();
        (int x, int y) = f.RipeWheat();

        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        await f.World.HarvestSave.ConfigureAwait(true);

        f.Store.Rows[(x, y)].Crop.Should().Be((byte)CropKind.None);
        f.Store.Commits[^1].Characters.Should().Contain(c => c.Id == f.State(Owner).SourceCharacter.Id);
    }

    [Fact]
    public async Task Harvest_ManyWithinASecond_SavesThemTogetherOnceAndLosesNothing()
    {
        Fixture f = new();
        (int X, int Y)[] plots = f.RipeRow(4);
        f.Act(FarmActionKind.Harvest, plots[0].X, plots[0].Y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        await f.World.HarvestSave.ConfigureAwait(true);
        int saves = f.Store.Commits.Count;

        for (int i = 1; i < plots.Length; i++)
        {
            f.World.StepFixedTick();
            f.Act(FarmActionKind.Harvest, plots[i].X, plots[i].Y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
            await f.World.HarvestSave.ConfigureAwait(true);
        }

        f.Store.Commits.Should().HaveCount(saves, "a save started less than a second ago");
        for (int i = 0; i < 30; i++)
        {
            f.World.StepFixedTick();
        }

        await f.World.HarvestSave.ConfigureAwait(true);

        f.Store.Commits.Should().HaveCount(saves + 1);
        foreach ((int x, int y) in plots)
        {
            f.Store.Rows[(x, y)].Crop.Should().Be((byte)CropKind.None);
        }

        CharacterRecord saved = f.Store.Commits[^1].Characters.Single(c => c.Id == f.State(Owner).SourceCharacter.Id);
        saved.InventoryBlob.Should().Equal(InventoryBinaryCodec.Serialize(f.State(Owner).Inventory), "the bag goes with its plots");
    }

    [Fact]
    public async Task Harvest_NotYetSaved_IsSavedBeforeAMailCommitWritesTheBag()
    {
        Fixture f = new();
        (int X, int Y)[] plots = f.RipeRow(2);
        f.Act(FarmActionKind.Harvest, plots[0].X, plots[0].Y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        await f.World.HarvestSave.ConfigureAwait(true);
        f.Act(FarmActionKind.Harvest, plots[1].X, plots[1].Y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        Guid owner = f.State(Owner).SourceCharacter.Id;
        MailTicket claim = new()
        {
            ConnectionId = Owner,
            Kind = MailRequestKind.Claim,
            Mail = new MailRecord(1L, Guid.NewGuid(), "Sender", owner, "Owner", string.Empty, 5L, [], long.MaxValue),
        };

        ValueTask prepared = f.World.Features.Mail.PrepareAsync(claim);
        // The commit saves the harvest first and then asks again, which takes another tick.
        Task answered = prepared.AsTask();
        await Eventually.UntilAsync(() => answered.IsCompleted, "the ticked world must answer", f.World.StepFixedTick, pauseMilliseconds: 2).ConfigureAwait(true);

        await answered.ConfigureAwait(true);
        claim.Result.Should().Be(MailResultCode.Ok);
        await claim.Held!.PriorWrites.ConfigureAwait(true);

        f.Store.Rows[plots[1]].Crop.Should().Be((byte)CropKind.None, "the commit holds the crop, so the plot is stored first");
    }

    [Fact]
    public async Task Harvest_NotYetSaved_IsNeverStoredWithoutTheBagWhenACommitTakesTheCharacter()
    {
        Fixture f = new();
        (int X, int Y)[] plots = f.RipeRow(2);
        f.Act(FarmActionKind.Harvest, plots[0].X, plots[0].Y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        await f.World.HarvestSave.ConfigureAwait(true);
        f.Act(FarmActionKind.Harvest, plots[1].X, plots[1].Y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        Guid owner = f.State(Owner).SourceCharacter.Id;
        int before = f.Store.Commits.Count;

        // The commit is never settled, as when it is refused or the server stops first.
        MailTicket claim = await ClaimMailAsync(f, owner).ConfigureAwait(true);
        await claim.Held!.PriorWrites.ConfigureAwait(true);

        f.Store.Commits.Skip(before).First(c => c.Plots.Count > 0).Characters
            .Should().Contain(c => c.Id == owner, "a crop leaves its plot only together with the bag that took it");
    }

    [Fact]
    public async Task Harvest_WhoseSaveFails_RefusesTheMailCommit_UntilItIsSaved()
    {
        Fixture f = new();
        (int X, int Y)[] plots = f.RipeRow(2);
        f.Act(FarmActionKind.Harvest, plots[0].X, plots[0].Y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        await f.World.HarvestSave.ConfigureAwait(true);
        f.Act(FarmActionKind.Harvest, plots[1].X, plots[1].Y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        Guid owner = f.State(Owner).SourceCharacter.Id;
        f.Store.Fails = true;

        // The second harvest is not saved yet, so the save the commit needs is the one that fails.
        MailTicket refused = await ClaimMailAsync(f, owner).ConfigureAwait(true);

        refused.Result.Should().Be(MailResultCode.Unavailable, "the commit would write the crop while its plot still holds it");
        refused.Held.Should().BeNull();

        f.Store.Fails = false;
        await f.Flush().ConfigureAwait(true);
        MailTicket repeated = await ClaimMailAsync(f, owner).ConfigureAwait(true);

        repeated.Result.Should().Be(MailResultCode.Ok);
        f.Store.Rows[plots[1]].Crop.Should().Be((byte)CropKind.None);
    }

    // Prompt 343 D10: one save does for a harvest and a commit that both ask before it has collected.
    [Fact]
    public async Task HarvestAndCommit_AskingWhileTheSaveWaitsItsTurn_ShareOneSave()
    {
        using HeldHuntStore hunts = new();
        Fixture f = new(hunts: hunts.Store);
        (int x, int y) = f.RipeWheat();
        await f.Flush().ConfigureAwait(true);
        await f.StartHuntAsync().ConfigureAwait(true);
        TaskCompletionSource hold = new(TaskCreationOptions.RunContinuationsAsynchronously);
        hunts.Hold = hold;
        Task holding = WorldProbe.Parts(f.World).HuntFlush.FlushAsync(CancellationToken.None);
        await Eventually.CompletesAsync(hunts.Held.Task, "the flush of the hunts takes the world's save turn").ConfigureAwait(true);

        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        Guid owner = f.State(Owner).SourceCharacter.Id;
        Task? commit;
        lock (WorldProbe.Gate(f.World))
        {
            f.World.Exchanges.MarkTraded(owner);
            commit = WorldProbe.Parts(f.World).Handovers.Admission.SaveExchangesFirstAsync(owner);
        }

        commit.Should().BeSameAs(f.World.HarvestSave, "neither has collected yet");
        hold.SetResult();
        await holding.ConfigureAwait(true);
        await commit!.ConfigureAwait(true);
    }

    private sealed class HeldHuntStore : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public HeldHuntStore()
        {
            _db.AsyncWriteGate = async (_, op, ct) =>
            {
                if (op == "UPSERT" && this.Hold is { } hold)
                {
                    this.Hold = null;
                    this.Held.SetResult();
                    await hold.Task.WaitAsync(ct).ConfigureAwait(false);
                }
            };
        }

        public TreasureHuntStore Store => _db.TreasureHunts;

        public TaskCompletionSource? Hold { get; set; }

        public TaskCompletionSource Held { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Dispose() => _db.Dispose();
    }

    [Fact]
    public async Task OwedTraveller_WhoseHuntIsNotSaved_KeepsTheChunksBackToo()
    {
        using BrokenHuntStore hunts = new();
        Fixture f = new(hunts: hunts.Store);
        (int x, int y) = f.RipeWheat();
        await f.Flush().ConfigureAwait(true);
        hunts.Fails = true;
        await f.StartHuntAsync().ConfigureAwait(true);
        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        await f.World.HarvestSave.ConfigureAwait(true);
        f.World.TrySnapshotAndLeaveForTransfer(Owner, out _, out _, out _).Should().BeTrue();
        f.World.TryPlaceStructure(Other, f.StandX + 3, f.StandY + 2, StructureKind.FarmPlot).Status.Should().Be(OpStatus.Ok);
        for (int tick = 0; tick < 300; tick++)
        {
            f.World.StepFixedTick();
        }

        f.World.Chunks.Buildings.TryGetStructure(f.StandX + 3, f.StandY + 2, out _).Should().BeTrue("the plot is built and paid");
        Guid other = f.State(Other).SourceCharacter.Id;
        int before = f.Store.Commits.Count;
        int beforeCharSaves = f.Store.CharacterSaves;
        int beforeChunkSaves = f.Store.ChunkSaves;

        Func<Task> flush = f.Flush;
        await flush.Should().ThrowAsync<Exception>().ConfigureAwait(true);

        f.Store.Commits.Skip(before).SelectMany(c => c.Characters).Should().NotContain(
            c => c.Id == other, "what was exchanged is saved together, and the traveller waits for its hunt");
        f.Store.CharacterSaves.Should().Be(beforeCharSaves);
        f.Store.ChunkSaves.Should().Be(beforeChunkSaves);
    }

    [Fact]
    public async Task Demolish_Returns_AreStoredWithTheChunkBeforeACommitWritesTheBag()
    {
        Fixture f = new();
        (int x, int y) = (f.StandX + 3, f.StandY + 2);
        f.World.TryPlaceStructure(Owner, x, y, StructureKind.FarmPlot).Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < 300; i++)
        {
            f.World.StepFixedTick();
        }

        f.World.Chunks.Buildings.TryGetStructure(x, y, out _).Should().BeTrue("the plot is built");
        await f.Flush().ConfigureAwait(true);
        f.World.TryDemolishStructure(Owner, x, y).Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < 300; i++)
        {
            f.World.StepFixedTick();
        }

        f.World.Chunks.Buildings.TryGetStructure(x, y, out _).Should().BeFalse("the plot is down");
        int before = f.Store.Commits.Count;

        MailTicket claim = await ClaimMailAsync(f, f.State(Owner).SourceCharacter.Id).ConfigureAwait(true);

        claim.Result.Should().Be(MailResultCode.Ok);
        f.Store.Commits.Skip(before).Should().Contain(c => c.Chunks.Count > 0 && c.Characters.Count > 0);
    }

    // A commit may save first and ask again, which takes more than one tick.
    private static async Task<MailTicket> ClaimMailAsync(Fixture f, Guid owner)
    {
        MailTicket claim = new()
        {
            ConnectionId = Owner,
            Kind = MailRequestKind.Claim,
            Mail = new MailRecord(1L, Guid.NewGuid(), "Sender", owner, "Owner", string.Empty, 5L, [], long.MaxValue),
        };
        Task answered = f.World.Features.Mail.PrepareAsync(claim).AsTask();
        await Eventually.UntilAsync(() => answered.IsCompleted, "the ticked world must answer", f.World.StepFixedTick, pauseMilliseconds: 2).ConfigureAwait(true);

        await answered.ConfigureAwait(true);
        return claim;
    }

    [Fact]
    public async Task Harvest_ByACharacterWhoseHuntIsNotSaved_KeepsThePlotBackWithTheBag()
    {
        using BrokenHuntStore hunts = new();
        Fixture f = new(hunts: hunts.Store);
        (int x, int y) = f.RipeWheat();
        await f.Flush().ConfigureAwait(true);
        hunts.Fails = true;
        await f.StartHuntAsync().ConfigureAwait(true);
        int before = f.Store.Commits.Count;

        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
        await f.World.HarvestSave.ConfigureAwait(true);

        f.Store.Commits.Skip(before).SelectMany(c => c.Characters).Should().NotContain(c => c.Id == f.State(Owner).SourceCharacter.Id);
        f.Store.Rows[(x, y)].Crop.Should().Be((byte)CropKind.Wheat, "the plot waits for the bag");

        hunts.Fails = false;
        await f.Flush().ConfigureAwait(true);

        f.Store.Rows[(x, y)].Crop.Should().Be((byte)CropKind.None);
        f.Store.Commits[^1].Characters.Should().Contain(c => c.Id == f.State(Owner).SourceCharacter.Id);
    }

    [Fact]
    public void Growth_AfterTheClockIsSetBack_IsNotCountedTwice()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithPumpkin();
        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot).Should().Be(OpStatus.Ok);
        f.Clock.Advance(TimeSpan.FromMinutes(10));
        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot).Should().Be(OpStatus.Ok);

        f.Clock.Advance(TimeSpan.FromMinutes(-5));
        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot).Should().Be(OpStatus.Ok);
        f.Clock.Advance(TimeSpan.FromMinutes(5));

        f.Grown(x, y).Should().Be(10 * 60);
    }

    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(0, -3, true)]
    [InlineData(4, 0, false)]
    [InlineData(0, -4, false)]
    public void PlotsOfAChunk_AreServedWithinTheChunkRequestReachOnly(int chunksEast, int chunksSouth, bool served)
    {
        Fixture f = new();
        (int x, int y) = f.RipeWheat();
        (int cx, int cy) = (Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
        f.World.TryGetSessionByConnection(Owner, out ConnectedPlayerSession? session).Should().BeTrue();
        f.World.Simulation.TryGetEntityByNetworkId(session!.PlayerNetworkId, out Entity player).Should().BeTrue();
        float chunk = Chunk2D.Size * f.World.TileSize;
        f.World.Simulation.Entities.SetTransform(player, new Transform2D(new Vector2((cx - chunksEast + 0.5f) * chunk, (cy - chunksSouth + 0.5f) * chunk)));

        using FarmPlotsChangedEvent packet = new();
        f.World.TryPopulateFarmPlotSync(Owner, cx, cy, 0, packet).Should().Be(served);
    }

    [Fact]
    public async Task AWorldWithoutFields_RefusesAPlotAndEveryHand()
    {
        RecordingOutboundSink sink = new();
        Fixture f = new(sink: sink, fields: false);
        (int x, int y) = (f.StandX, f.StandY + 2);

        f.World.TryPlaceStructure(Owner, x, y, StructureKind.FarmPlot).Status.Should().NotBe(OpStatus.Ok);
        f.World.StepFixedTick();

        sink.SystemNotices.Should().Contain(n => n.Kind == SystemNoticeKind.FarmGroundUnsuitable);
        f.Act(FarmActionKind.Plant, x, y, Fixture.SeedSlot).Should().Be(OpStatus.Forbidden);
        f.World.StepFixedTick();
        using FarmPlotsChangedEvent packet = new();
        f.World.TryPopulateFarmPlotSync(Owner, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), 0, packet).Should().BeFalse();
        await f.Flush().ConfigureAwait(true);
        f.Store.Rows.Should().BeEmpty();
    }

    [Fact]
    public void Harvest_FromTheSaddle_IsRefused()
    {
        Fixture f = new();
        (int x, int y) = f.RipeWheat();
        f.State(Owner).Inventory.SetSlot(6, new ItemSlot(440U, 1, InstanceId: 999UL, Durability: 100f));

        f.Act(FarmActionKind.Harvest, x, y, 6).Should().Be(OpStatus.Invalid);
        f.Count("wheat").Should().Be(0);
        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void StepFixedTick_WithIdlePlots_AllocatesNoMoreThanWithout()
    {
        Fixture f = new(sink: new TestSinks());
        _ = f.PlotWithWheat();
        for (int i = 0; i < 1800; i++)
        {
            f.World.StepFixedTick();
        }

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 0, _ => f.World.StepFixedTick());

        window.BytesPerIteration.Should().BeLessThanOrEqualTo(ServerTickAllocationTests.MaxBytesPerTick, $"plots cost the tick nothing ({window})");
    }

    private sealed class BrokenHuntStore : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public BrokenHuntStore()
        {
            _db.BeforeWriteHook = (_, op) =>
            {
                if (op == "UPSERT" && this.Fails)
                {
                    throw new IOException("disk gone");
                }
            };
        }

        public TreasureHuntStore Store => _db.TreasureHunts;

        public bool Fails { get; set; }

        public void Dispose() => _db.Dispose();
    }

    [Fact]
    public void Harvest_CountsForTheQuestOnlyOnTheHarvestersOwnPlot()
    {
        Fixture f = new();
        (int x, int y) = f.RipeWheat();
        f.World.TryUpdateBuildPermission(Owner, "Other", allow: true).Should().Be(OpStatus.Ok);
        f.State(Owner).Quest = QuestWorldFixture.QuestAt("mastery_harvest");
        f.State(Other).Quest = QuestWorldFixture.QuestAt("mastery_harvest");

        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot, Other).Should().Be(OpStatus.Ok);

        f.State(Other).Quest.Progress.Should().Be(0L, "a guest's harvest is not from an own plot");
        f.State(Owner).Quest.Progress.Should().Be(0L);

        (x, y) = f.RipeRow(1)[0];
        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);

        f.State(Owner).Quest.Progress.Should().Be(1L);
    }

    private sealed partial class Fixture
    {
        public const byte SeedSlot = 0;
        public const byte CanSlot = 1;
        public const byte HoeSlot = 2;
        public const byte PumpkinSlot = 3;
        public const byte EmptySlot = 4;

        private readonly CarbonDatabase? _stores;
        private readonly TreasureHuntStore? _hunts;
        private readonly bool _weatherOn;
        private readonly bool _fields;
        private readonly int _plotLimit;
        private readonly TestSinks? _sink;
        private readonly Dictionary<ulong, Guid> _ids;
        private readonly RecordingOutboundSink _recording = new();
        private ulong _sequence;

        public RecordingOutboundSink Sink => _recording;

        public Fixture(bool weather = false, bool creative = false, int plotLimit = 64, CarbonDatabase? stores = null, TestSinks? sink = null, TreasureHuntStore? hunts = null, bool fixedIds = false, bool fields = true)
        {
            _ids = new()
            {
                [Owner] = fixedIds ? new Guid("00000000-0000-0000-0000-000000000081") : Guid.NewGuid(),
                [Other] = fixedIds ? new Guid("00000000-0000-0000-0000-000000000082") : Guid.NewGuid(),
            };
            _hunts = hunts;
            _fields = fields;
            _weatherOn = weather;
            _plotLimit = plotLimit;
            _stores = stores;
            _sink = sink;
            this.Store = new FarmPlotProbe(_db);
            this.Weather = WeatherRules.LoadFromJson(File.ReadAllText(Path.Combine(s_configDir, "weather.json")));
            this.World = this.Create();
            this.StandX = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);
            this.StandY = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);
            this.Prepare();
            this.Enter(Owner, "Owner", 0, creative);
            this.Enter(Other, "Other", 1, creative);
            this.World.StepFixedTick();
        }

        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public AuthoritativeWorld World { get; private set; }

        public ManualClock Clock { get; } = new(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));

        public FarmPlotProbe Store { get; }

        public Carbon.Application.Data.Stores.World.ChunkDeltaStore Chunks => _db.ChunkDeltas;

        public CharacterStore Characters => _db.Characters;

        public WeatherRules Weather { get; }

        public int StandX { get; }

        public int StandY { get; }

        public DateTimeOffset StartOfRain()
        {
            Carbon.Primitives.Random.GameplayKey key = TestGameplayEntropy.Create(103UL).WeatherKey;
            long period = this.Clock.Now.ToUnixTimeSeconds() / this.Weather.PeriodSeconds;
            while (this.Weather.Resolve(key, period) == WeatherKind.Clear)
            {
                period++;
            }

            return DateTimeOffset.FromUnixTimeSeconds(period * this.Weather.PeriodSeconds);
        }

        public PlayerState State(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public int Count(string code) => this.State(Owner).Inventory.CountItem(s_economy.ItemRules.ItemCatalog.ResolveId(code));

        public (int X, int Y)[] RipeRow(int count)
        {
            (int X, int Y)[] plots = new (int X, int Y)[count];
            for (int i = 0; i < count; i++)
            {
                plots[i] = (this.StandX - 1 + i, this.StandY + 1);
                this.World.PlaceOwnedStructure(_ids[Owner], plots[i].X, plots[i].Y, StructureKind.FarmPlot, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
                this.Act(FarmActionKind.Plant, plots[i].X, plots[i].Y, SeedSlot).Should().Be(OpStatus.Ok);
                this.Act(FarmActionKind.Water, plots[i].X, plots[i].Y, CanSlot).Should().Be(OpStatus.Ok);
            }

            this.Clock.Advance(TimeSpan.FromSeconds(WheatSeconds));
            return plots;
        }

        public (int X, int Y) PlotWithWheat() => this.PlotWith(SeedSlot);

        public (int X, int Y) PlotWithPumpkin() => this.PlotWith(PumpkinSlot);

        public (int X, int Y) RipeWheat()
        {
            (int x, int y) = this.PlotWithWheat();
            this.Act(FarmActionKind.Water, x, y, CanSlot).Should().Be(OpStatus.Ok);
            this.Clock.Advance(TimeSpan.FromSeconds(WheatSeconds));
            return (x, y);
        }

        public OpStatus Act(FarmActionKind action, int x, int y, byte slot, ulong connection = Owner)
        {
            _ = this.World.TrySelectHotbarSlot(connection, slot);
            return this.World.TryFarmAction(connection, action, x, y);
        }

        public (CropKind Crop, int Grown) Sync(ulong connection, int x, int y)
        {
            using FarmPlotsChangedEvent packet = new();
            this.World.TryPopulateFarmPlotSync(connection, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), 0, packet).Should().BeTrue();
            FarmPlotWire plot = packet.Plots.Single(p => p.TileX == x && p.TileY == y);
            return (plot.Crop, plot.GrownSeconds);
        }

        public int Grown(int x, int y) => this.Sync(Owner, x, y).Grown;

        public void Demolish(int x, int y)
        {
            this.World.TryDemolishStructure(Owner, x, y).Status.Should().Be(OpStatus.Ok);
            for (int i = 0; i < 200; i++)
            {
                this.World.StepFixedTick();
            }

            this.World.Chunks.Buildings.TryGetStructure(x, y, out _).Should().BeFalse();
        }

        // Uses a map and waits for the hunt it starts; the hunt stays unsaved until a save succeeds.
        public async Task StartHuntAsync()
        {
            this.State(Owner).Inventory.SetSlot(6, this.Stack("old_treasure_map", 1));
            _ = this.World.TrySelectHotbarSlot(Owner, 6);
            for (int i = 0; i < 60; i++)
            {
                this.World.StepFixedTick(); // the item cooldown
            }

            Vector2 position = this.World.Simulation.Entities.GetTransform(this.State(Owner).Entity).Position;
            this.World.EnqueueAttackInput(Owner, 0UL, position + new Vector2(10f, 0f), 6).Should().Be(OpStatus.Ok);
            this.World.StepFixedTick();
            uint map = s_economy.ItemRules.ItemCatalog.ResolveId("old_treasure_map");
            for (int i = 0; i < 4 && this.State(Owner).Inventory.CountItem(map) > 0; i++)
            {
                await this.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
                for (int tick = 0; tick < 70; tick++)
                {
                    this.World.StepFixedTick();
                }
            }

            this.State(Owner).Inventory.CountItem(s_economy.ItemRules.ItemCatalog.ResolveId("old_treasure_map")).Should().Be(0, $"the hunt began ({string.Join(',', _recording.TreasureStatuses.Select(t => t.Event))}; selected {this.State(Owner).Session.SelectedHotbarSlot}; held {this.State(Owner).Inventory.GetSlot(6).Quantity})");
        }

        public Task Flush() => this.World.FlushDirtyPersistenceAsync();

        public async Task Restart()
        {
            await this.Flush().ConfigureAwait(true);
            List<CharacterRecord> heroes = [this.State(Owner).SourceCharacter, this.State(Other).SourceCharacter];
            Dictionary<(int, int), ChunkDeltaRecord> chunks = [];
            foreach (ChunkDeltaRecord record in this.Store.Commits.SelectMany(c => c.Chunks))
            {
                chunks[(record.ChunkX, record.ChunkY)] = record;
            }

            if (_stores is null)
            {
                _ = this.Chunks.LoadAllAsync(default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<ChunkDeltaRecord>>([.. chunks.Values]));
            }

            this.World = this.Create();
            await this.World.InitializeFromStoreAsync().ConfigureAwait(true);
            this.Prepare();
            this.World.TryEnterWorld(Owner, heroes[0]).Status.Should().Be(OpStatus.Ok);
            this.World.TryEnterWorld(Other, heroes[1]).Status.Should().Be(OpStatus.Ok);
            this.World.StepFixedTick();
        }

        public void SetTile(int x, int y, BiomeKind biome) =>
            this.World.Chunks.LayTile(x, y, new MapTile(biome, 0.5f, 0.5f, 0.5f, false, 0));

        public void MoveTo(ulong connection, int tileX, int tileY)
        {
            PlayerState state = this.State(connection);
            Carbon.Simulation.ECS.Components.Transform2D transform = this.World.Simulation.Entities.GetTransform(state.Entity);
            this.World.Simulation.Entities.SetTransform(state.Entity, transform with { Position = new Vector2((tileX + 0.5f) * 32f, (tileY + 1.5f) * 32f) });
        }

        public void Enter(ulong connection, string name, int column, bool creative)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(SeedSlot, this.Stack("wheat_seed", 64));
            bag.SetSlot(CanSlot, this.Stack("watering_can", 1) with { InstanceId = ++_sequence, Durability = 20f });
            bag.SetSlot(HoeSlot, this.Stack("hoe", 1) with { InstanceId = ++_sequence });
            bag.SetSlot(PumpkinSlot, this.Stack("pumpkin_seed", 8));
            bag.SetSlot(5, this.Stack("wood_log", 99));
            CharacterRecord hero = new(
                _ids[connection],
                Guid.NewGuid(),
                name,
                Power: 100UL,
                Look: default,
                PositionX: (this.StandX + column + 0.5f) * 32f,
                PositionY: (this.StandY + 0.5f) * 32f,
                CurrentHealth: 100f,
                MaxHealth: 100f,
                SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                UpdatedAtUtc: this.Clock.Now,
                Flags: CharacterTraits.StarterLoadoutGranted | (creative ? CharacterTraits.CreativeMode : default));
            this.World.TryEnterWorld(connection, this.World.Newest(hero)).Status.Should().Be(OpStatus.Ok);
        }

        public ItemSlot Stack(string code, int quantity) => new(s_economy.ItemRules.ItemCatalog.ResolveId(code), quantity);

        private (int X, int Y) PlotWith(byte seedSlot)
        {
            (int x, int y) = (this.StandX, this.StandY + 2);
            this.World.TryPlaceStructure(Owner, x, y, StructureKind.FarmPlot).Status.Should().Be(OpStatus.Ok);
            for (int i = 0; i < 300; i++)
            {
                this.World.StepFixedTick();
            }

            this.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile built).Should().BeTrue("the plot is built");
            built.Type.Should().Be(StructureKind.FarmPlot);
            this.Act(FarmActionKind.Plant, x, y, seedSlot).Should().Be(OpStatus.Ok);
            return (x, y);
        }

        private void Prepare()
        {
            for (int y = this.StandY - 4; y <= this.StandY + 6; y++)
            {
                for (int x = this.StandX - 9; x <= this.StandX + 9; x++)
                {
                    this.SetTile(x, y, BiomeKind.LushPlains);
                }
            }
        }

        // No wandering monsters: only the hunt matters here.
        private static Carbon.Creatures.CreatureContent QuietCreatures()
        {
            Carbon.Creatures.CreatureContent loaded = Carbon.Creatures.CreatureContent.LoadDefault();
            Carbon.Creatures.CreatureContent creatures = loaded with { Spawning = loaded.Spawning with { PlayerBudget = 0 } };
            return creatures;
        }

        private AuthoritativeWorld Create()
        {
            FarmingRules rules = FarmingRules.LoadFromJson(File.ReadAllText(Path.Combine(s_configDir, "farming.json"))
                .Replace("\"plotLimit\": 64", $"\"plotLimit\": {_plotLimit}", StringComparison.Ordinal));
            return TestWorld.Create(_sink ?? _recording, d => d with
            {
                ChunkDeltaStore = _stores?.ChunkDeltas ?? this.Chunks,
                CharacterStore = _stores?.Characters ?? this.Characters,
                FarmPlots = _stores?.FarmPlots ?? _db.FarmPlots,
                WorldRows = _stores?.WorldRows ?? _db.WorldRows,
                Farming = _fields ? rules : null,
                FarmingOdds = FarmingRules.LoadOdds(File.ReadAllText(Path.Combine(s_configDir, "farming_odds.json"))),
                Weather = _weatherOn ? this.Weather : null,
                Time = this.Clock,
                Economy = _hunts is null ? s_economy : s_treasureEconomy,
                TreasureStore = _hunts,
                Creatures = _hunts is null ? d.Creatures : QuietCreatures(),
                Entropy = TestGameplayEntropy.Create(103UL),
            });
        }
    }

    private sealed class FarmPlotProbe
    {
        private readonly CarbonDatabase _db;

        public FarmPlotProbe(CarbonDatabase db)
        {
            _db = db;
            _db.WorldRows.AfterCommitHook = commit => this.Commits.Add(commit);
            _db.BeforeWriteHook = (table, _) =>
            {
                if (table == "characters")
                {
                    this.CharacterSaves++;
                }
                else if (table == "world_chunk_deltas")
                {
                    this.ChunkSaves++;
                }
                else if (table == "world_rows" && this.Fails)
                {
                    throw new IOException("farm_plots store offline");
                }
            };
            _db.AsyncWriteGate = async (table, _, ct) =>
            {
                if (table == "world_rows" && this.Hold is { } hold)
                {
                    this.Hold = null;
                    this.Holding = true;
                    try
                    {
                        await hold.WaitAsync(ct).ConfigureAwait(false);
                    }
                    finally
                    {
                        this.Holding = false;
                    }
                }
            };
        }

        public List<WorldRowsCommit> Commits { get; } = [];

        public IReadOnlyDictionary<(int X, int Y), FarmPlotRecord> Rows =>
            _db.FarmPlots.LoadAsync("overworld").GetAwaiter().GetResult().ToDictionary(p => (p.TileX, p.TileY));

        public bool Fails { get; set; }

        public Task? Hold { get; set; }

        public bool Holding { get; private set; }

        public int CharacterSaves { get; private set; }

        public int ChunkSaves { get; private set; }
    }
}
