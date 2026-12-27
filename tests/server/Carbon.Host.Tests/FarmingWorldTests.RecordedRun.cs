// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using static Carbon.Host.Tests.DefenceWorldFixture;

namespace Carbon.Host.Tests;

/// <summary>
/// One run over a field (prompt 262) that writes down what is sent, stored and carried after each step, compared with
/// <c>Recordings/farming-field.txt</c>. A change of the farming's shape leaves the text as it is. To write it again after a
/// change of behaviour, set <c>CARBON_FARM_RUN_OUT</c> to a file and copy the file over it.
/// </summary>
public sealed partial class FarmingWorldTests
{
    [Fact]
    public async Task RecordedRun_OverAField_WritesTheSameAsBefore()
    {
        List<string> texts = [await PlayFieldAsync().ConfigureAwait(true), await PlayRuinAsync().ConfigureAwait(true)];
        string text = string.Concat(texts);
        if (Environment.GetEnvironmentVariable("CARBON_FARM_RUN_OUT") is { Length: > 0 } path)
        {
            await File.WriteAllTextAsync(path, text).ConfigureAwait(true);
        }

        string[] expected = (await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Recordings", "farming-field.txt")).ConfigureAwait(true))
            .ReplaceLineEndings("\n").Split('\n');
        string[] actual = text.Split('\n');
        for (int i = 0; i < Math.Min(expected.Length, actual.Length); i++)
        {
            actual[i].Should().Be(expected[i], $"line {i + 1} of the recorded run");
        }

        actual.Should().HaveCount(expected.Length);
    }

    // Six crops, rain, a roof built and torn down, a sprinkler, a full bag, a stranger, a failed store and a transfer
    // while a save is running.
    private static async Task<string> PlayFieldAsync()
    {
        TranscriptSink sink = new();
        Fixture f = new(weather: true, sink: sink, fixedIds: true);
        FarmingRecordedRun run = new(sink);
        (int sx, int sy) = (f.StandX, f.StandY);
        InventoryContainer bag = f.State(Owner).Inventory;
        bag.SetSlot(6, f.Stack("carrot_seed", 4));
        bag.SetSlot(7, f.Stack("potato_seed", 4));
        bag.SetSlot(8, f.Stack("tomato_seed", 4));
        bag.SetSlot(9, f.Stack("moonflower_seed", 4));

        void Note(string step, params string[] results)
        {
            using FarmPlotsChangedEvent packet = new();
            List<string> sync = [];
            for (int cy = Chunk2D.ToChunkCoord(sy - 4); cy <= Chunk2D.ToChunkCoord(sy + 8); cy++)
            {
                for (int cx = Chunk2D.ToChunkCoord(sx - 9); cx <= Chunk2D.ToChunkCoord(sx + 9); cx++)
                {
                    if (f.World.TryPopulateFarmPlotSync(Owner, cx, cy, 0, packet))
                    {
                        sync.AddRange(Enumerable.Range(0, packet.TileXs.Length).Select(i =>
                            $"sync {packet.TileXs[i]},{packet.TileYs[i]} crop={packet.Crops[i]} flags={packet.PlotFlags[i]} grown={packet.GrownSeconds[i]} watered={packet.WateredSeconds[i]}"));
                    }
                }
            }

            run.Step(
                step,
                results,
                sync,
                FarmingRecordedRun.Rows(f.Store.Rows.Values, id => id.ToString("x16", System.Globalization.CultureInfo.InvariantCulture)),
                FarmingRecordedRun.Bag("owner", f.State(Owner).Inventory),
                FarmingRecordedRun.Bag("other", f.State(Other).Inventory));
        }

        string Act(FarmActionKind action, int x, int y, byte slot, ulong connection = Owner) =>
            $"{action} {x},{y} slot={slot} by={connection} -> {f.Act(action, x, y, slot, connection)}";

        string Place(int x, int y, StructureKind kind) => $"place {kind} {x},{y} -> {f.Place(Owner, x, y, kind)}";

        List<string> built = [];
        (int X, int Y)[] plots = [.. Enumerable.Range(0, 5).Select(i => (sx - 2 + i, sy + 2)), (sx, sy + 4)];
        foreach ((int x, int y) in plots)
        {
            built.Add(Place(x, y, StructureKind.FarmPlot));
        }

        Note("six plots built", [.. built]);
        byte[] seeds = [Fixture.SeedSlot, 6, 7, 8, Fixture.PumpkinSlot, 9];
        List<string> planted = [.. plots.Take(5).Select((p, i) => Act(FarmActionKind.Plant, p.X, p.Y, seeds[i]))];
        f.MoveTo(Owner, sx, sy + 2);
        planted.Add(Act(FarmActionKind.Plant, plots[5].X, plots[5].Y, seeds[5]));
        f.MoveTo(Owner, sx, sy - 1);
        Note("planted", [.. planted]);
        Note(
            "refusals",
            Act(FarmActionKind.Plant, plots[0].X, plots[0].Y, 6),
            Act(FarmActionKind.Harvest, plots[0].X, plots[0].Y, Fixture.EmptySlot),
            Act(FarmActionKind.Clear, plots[0].X, plots[0].Y, Fixture.EmptySlot),
            Act(FarmActionKind.Water, plots[0].X, plots[0].Y, Fixture.EmptySlot),
            Act(FarmActionKind.Harvest, sx + 8, sy + 2, Fixture.EmptySlot),
            Act(FarmActionKind.Water, sx + 1, sy - 1, Fixture.CanSlot));
        Note(
            "a stranger's hand",
            Act(FarmActionKind.Water, plots[0].X, plots[0].Y, Fixture.CanSlot, Other),
            Act(FarmActionKind.Clear, plots[1].X, plots[1].Y, Fixture.HoeSlot, Other));
        Note(
            "watered",
            Act(FarmActionKind.Water, plots[0].X, plots[0].Y, Fixture.CanSlot),
            Act(FarmActionKind.Water, plots[1].X, plots[1].Y, Fixture.CanSlot));
        f.SetTile(sx - 1, sy - 1, BiomeKind.DeepOcean);
        Note("the can filled", Act(FarmActionKind.Water, sx - 1, sy - 1, Fixture.CanSlot));

        f.Clock.Advance(TimeSpan.FromSeconds(300));
        Note("five minutes later");
        DateTimeOffset rain = f.StartOfRain();
        f.Clock.Now = rain;
        Note("rain begins");
        f.Clock.Advance(TimeSpan.FromSeconds(f.Weather.PeriodSeconds / 2));
        Note("half a period of rain");

        (int rx, int ry) = plots[5];
        List<string> walls = [];
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx != 0 || dy != 0)
                {
                    walls.Add(Place(rx + dx, ry + dy, StructureKind.WoodWall));
                }
            }
        }

        Note("a roof over the moonflower", [.. walls]);
        f.Clock.Advance(TimeSpan.FromSeconds(200));
        _ = f.World.DamageStructureFromMonster(rx, ry - 1, 1_000_000f);
        _ = f.World.DamageStructureFromMonster(rx, ry + 1, 1_000_000f);
        f.World.StepFixedTick();
        Note("the roof torn down");

        Note("a sprinkler", Place(plots[2].X, plots[2].Y + 1, StructureKind.Sprinkler), Act(FarmActionKind.Water, plots[2].X, plots[2].Y, Fixture.CanSlot));
        f.Clock.Advance(TimeSpan.FromHours(2));
        _ = f.World.DamageStructureFromMonster(plots[2].X, plots[2].Y + 1, 1_000_000f);
        f.World.StepFixedTick();
        Note("two hours later the sprinkler breaks");
        _ = f.World.TryUpdateBuildPermission(Owner, "Other", allow: true);
        Note("a friend clears", Act(FarmActionKind.Clear, plots[1].X, plots[1].Y, Fixture.HoeSlot, Other));

        await f.Flush().ConfigureAwait(true);
        Note("flushed");

        uint wood = s_economy.ItemRules.ItemCatalog.ResolveId("wood_log");
        List<int> filled = [];
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (f.State(Owner).Inventory.GetSlot(i).IsEmpty)
            {
                f.State(Owner).Inventory.SetSlot(i, new ItemSlot(wood, 99));
                filled.Add(i);
            }
        }

        Note("a full bag", Act(FarmActionKind.Harvest, plots[0].X, plots[0].Y, Fixture.EmptySlot));
        foreach (int i in filled)
        {
            f.State(Owner).Inventory.SetSlot(i, ItemSlot.Empty);
        }

        string harvest = Act(FarmActionKind.Harvest, plots[0].X, plots[0].Y, Fixture.EmptySlot);
        await f.World.HarvestSave.ConfigureAwait(true);
        Note("harvested and saved", harvest);

        f.Store.Fails = true;
        harvest = Act(FarmActionKind.Harvest, plots[2].X, plots[2].Y, Fixture.EmptySlot);
        for (int i = 0; i < 31; i++)
        {
            f.World.StepFixedTick();
        }

        await f.World.HarvestSave.ConfigureAwait(true);
        Func<Task> flush = f.Flush;
        await flush.Should().ThrowAsync<Exception>().ConfigureAwait(true);
        Note("the store fails", harvest);
        f.Store.Fails = false;
        await f.Flush().ConfigureAwait(true);
        Note("the store is back");

        for (int i = 0; i < 31; i++)
        {
            f.World.StepFixedTick();
        }

        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Store.Hold = release.Task;
        harvest = Act(FarmActionKind.Harvest, plots[3].X, plots[3].Y, Fixture.EmptySlot);
        Task saving = f.World.HarvestSave;
        await Eventually.UntilAsync(() => f.Store.Holding, "the save reaches the store", pauseMilliseconds: 2).ConfigureAwait(true);
        _ = Act(FarmActionKind.Water, plots[4].X, plots[4].Y, Fixture.CanSlot);
        InventoryContainer carried = f.State(Owner).Inventory;
        f.World.TrySnapshotAndLeaveForTransfer(Owner, out CharacterRecord? left, out _, out _).Should().BeTrue();
        bool owedBefore = f.World.OwesCharacterSaves;
        Task transfer = f.World.FlushTransferredPlayerAsync(left!);
        release.SetResult();
        await saving.ConfigureAwait(true);
        await transfer.ConfigureAwait(true);
        f.Store.Hold = null;
        run.Step(
            "a transfer in the middle of a save",
            [harvest, $"owed before={owedBefore} after={f.World.OwesCharacterSaves}"],
            f.Store.Commits.Select((c, i) => $"commit {i}: plots={c.Plots.Count} removed={c.Removed.Count} characters={c.Characters.Count} chunks={c.Chunks.Count}"),
            FarmingRecordedRun.Rows(f.Store.Rows.Values, id => id.ToString("x16", System.Globalization.CultureInfo.InvariantCulture)),
            FarmingRecordedRun.Bag("owner", carried));
        return run.Text;
    }

    // A plot and its sprinkler broken in a battle, and both built again when it is won.
    private static async Task<string> PlayRuinAsync()
    {
        TranscriptSink sink = new();
        FarmingRecordedRun run = new(sink);
        using DefenceWorldFixture f = await CreateAsync(sink: sink).ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        await f.EnterDistantGuardAsync(owner).ConfigureAwait(true);
        (int x, int y) = (f.SpawnX, f.SpawnY + 2);
        for (int dx = -1; dx <= 1; dx++)
        {
            f.World.Chunks.LayTile(x + dx, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        }

        f.Place(owner, x, y, StructureKind.FarmPlot);
        f.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        InventoryContainer bag = state!.Inventory;
        bag.SetSlot(1, new ItemSlot(f.Economy.Items.ResolveId("wheat_seed"), 1));
        _ = f.World.TrySelectHotbarSlot(Conn, 1);
        string planted = $"plant -> {f.World.TryFarmAction(Conn, FarmActionKind.Plant, x, y)}";
        _ = f.World.TrySelectHotbarSlot(Conn, 0);
        f.Place(owner, x - 1, y, StructureKind.Sprinkler);

        string Sync()
        {
            using FarmPlotsChangedEvent packet = new();
            return f.World.TryPopulateFarmPlotSync(Conn, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), 0, packet)
                ? $"sync crop={packet.Crops[0]} flags={packet.PlotFlags[0]} grown={packet.GrownSeconds[0]}"
                : "sync none";
        }

        async Task NoteAsync(string step, params string[] results)
        {
            await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            IReadOnlyList<FarmPlotRecord> rows = await f.FarmPlots.LoadAsync(f.World.WorldId).ConfigureAwait(true);
            run.Step(
                step,
                results,
                [Sync()],
                FarmingRecordedRun.Rows(rows, id => id == StructureOwners.OwnerIdOf(owner) ? "owner" : "?"),
                FarmingRecordedRun.Bag("owner", bag));
        }

        await NoteAsync("a sprinkled plot", planted).ConfigureAwait(true);
        f.Clock.Advance(TimeSpan.FromSeconds(100));
        f.Blow();
        f.Break(x, y);
        f.Break(x - 1, y);
        await NoteAsync("plot and sprinkler in ruins").ConfigureAwait(true);
        f.Clock.Advance(TimeSpan.FromSeconds(600));
        await NoteAsync("ten minutes of ruin", $"harvest -> {f.World.TryFarmAction(Conn, FarmActionKind.Harvest, x, y)}").ConfigureAwait(true);
        f.Win();
        await NoteAsync("both built again").ConfigureAwait(true);
        f.Clock.Advance(TimeSpan.FromSeconds(100));
        await NoteAsync("growing again").ConfigureAwait(true);
        return run.Text;
    }
}
