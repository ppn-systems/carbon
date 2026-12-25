// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// One owned furnace and everything that happens to it: two viewers, a stranger, a held bag, fuel that runs out, an output
/// that fills, an input taken mid-smelt, a demolition while open and stocked, and a restart mid-smelt after hours down. The
/// chunk rows the store holds are written too.
/// </summary>
internal sealed class FurnaceScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Smith = 5001UL;
    private const ulong Mate = 5002UL;
    private const ulong Stranger = 5003UL;

    private readonly ScriptCast _cast = new(clock, economy, scene: 5);

    public async Task PlayAsync(ICollection<string> marks)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
        CharacterRecord smith = await this.CreateAsync(stores, "Smith", new Vector2(0f, 0f),
            (0, _cast.Item("copper_ore", 12)), (1, _cast.Item("wood_plank", 2)), (2, _cast.Item("coal", 3)), (3, _cast.Item("iron_ore", 2))).ConfigureAwait(false);
        CharacterRecord mate = await this.CreateAsync(stores, "Mate", new Vector2(0f, 32f), (0, _cast.Item("copper_ore", 2))).ConfigureAwait(false);
        CharacterRecord stranger = await this.CreateAsync(stores, "Passer", new Vector2(0f, -32f), (0, _cast.Item("coal", 1))).ConfigureAwait(false);

        AuthoritativeWorld world = this.CreateWorld(stores);
        await world.InitializeFromStoreAsync().ConfigureAwait(false);
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        int x = (int)MathF.Floor(spawn.X / 32f) + 2;
        int y = (int)MathF.Floor(spawn.Y / 32f);
        LayPlain(world, x, y);
        Grant(world, smith, mate);
        ScriptStage stage = new(clock, world.StepFixedTick);
        foreach ((ulong connection, CharacterRecord record) in new[] { (Smith, smith), (Mate, mate), (Stranger, stranger) })
        {
            text.Note("enter", world.TryEnterWorld(connection, record));
            stage.Step(2);
        }

        world.PlaceOwnedStructure(smith.Id, x, y, StructureKind.Furnace, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
        stage.Step(2);

        await this.ShareAsync(world, stage, x, y).ConfigureAwait(false);
        await this.RunDryAsync(world, stage, x, y).ConfigureAwait(false);
        await this.FillTheOutputAsync(world, stage, x, y).ConfigureAwait(false);
        await this.HoldABagAsync(world, stage, x, y).ConfigureAwait(false);
        await this.DemolishAsync(world, stage, x, y).ConfigureAwait(false);
        await this.RestartAsync(world, stores, stage, x, y, smith, mate).ConfigureAwait(false);

        foreach (string mark in (string[])
            [
                "smith Open Ok", "stranger Open Forbidden", "held Take Forbidden", "full Take Ok", "out Take Ok", "gone SendFurnaceStatus",
                "chunk row", "restarted furnace",
            ])
        {
            marks.Add(mark);
        }
    }

    private static void LayPlain(AuthoritativeWorld world, int x, int y)
    {
        for (int ty = y - 4; ty <= y + 4; ty++)
        {
            for (int tx = x - 6; tx <= x + 4; tx++)
            {
                world.Chunks.LayTile(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }
    }

    private static void Grant(AuthoritativeWorld world, CharacterRecord owner, CharacterRecord guest) =>
        world.LoadBuildPermissions([(StructureOwners.OwnerIdOf(owner.Id), StructureOwners.OwnerIdOf(guest.Id))]);

    private AuthoritativeWorld CreateWorld(PersistenceStores stores) => TestWorld.Create(text, d => d with
    {
        WorldKind = WorldKind.Overworld,
        Economy = economy,
        ChunkDeltaStore = stores.ChunkDeltas,
        CharacterStore = stores.Characters,
        Creatures = TestCreatures.WithoutWanderers(),
        Entropy = TestGameplayEntropy.Create(286UL),
        Time = clock,
    });

    private async Task<CharacterRecord> CreateAsync(PersistenceStores stores, string name, Vector2 offset, params (int Slot, ItemSlot Item)[] bag)
    {
        // The spawn point of the script's seed: the same for every world of this scene.
        using TestDatabase scratch = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores idle = await scratch.OpenWithSchemaAsync().ConfigureAwait(false);
        Vector2 spawn = this.CreateWorld(idle).DefaultSpawnWorldPosition;
        CharacterRecord record = _cast.Character(name, "overworld", spawn + offset, 0L, bag);
        (await stores.Accounts.TryCreateAsync(new AccountRecord(record.AccountId, name, name, new PasswordVerifier(string.Empty), clock.Now, false))
            .ConfigureAwait(false)).Should().BeTrue();
        (await stores.Characters.TryCreateAsync(record).ConfigureAwait(false)).Should().BeTrue();
        return record;
    }

    private async Task<OpStatus> OpenAsync(AuthoritativeWorld world, ScriptStage stage, string label, ulong who, int x, int y, bool open = true)
    {
        WorldMutationOutcome outcome = await stage.AnswerAsync(world.Smelting.SubmitFurnaceOpenAsync(who, x, y, open)).ConfigureAwait(false);
        text.Note($"{label} {(open ? "Open" : "Close")} {outcome.Status}", who, outcome);
        return outcome.Status;
    }

    private async Task MoveAsync(
        AuthoritativeWorld world, ScriptStage stage, string label, ulong who, int x, int y, FurnaceSlot slot, bool take, ushort bagSlot, ushort quantity,
        string expected)
    {
        WorldMutationOutcome outcome = await stage.AnswerAsync(world.Smelting.SubmitFurnaceTransferAsync(
            who, x, y, slot, take, bagSlot, quantity, expected.Length == 0 ? (ushort)0 : (ushort)_cast.Id(expected))).ConfigureAwait(false);
        text.Note($"{label} {(take ? "Take" : "Put")} {outcome.Status}", who, slot, outcome);
    }

    private void NoteFurnace(AuthoritativeWorld world, string label, int x, int y)
    {
        FurnaceState furnace = default;
        if (world.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta) && delta is not null)
        {
            _ = delta.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out furnace);
        }

        bool stands = world.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile) && tile.Type == StructureKind.Furnace;
        text.Note($"{label} furnace", stands, stands ? tile.DoorState : default, furnace);
    }

    private void NoteBag(AuthoritativeWorld world, ulong who)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        bool found = world.TryGetInventorySnapshot(who, slots);
        text.Note("bag", who, found, slots.Where(s => !s.Slot.IsEmpty).ToArray());
    }

    private async Task NoteRowsAsync(PersistenceStores stores)
    {
        foreach (ChunkDeltaRecord row in (await stores.ChunkDeltas.LoadAllAsync().ConfigureAwait(false)).OrderBy(r => r.ChunkY).ThenBy(r => r.ChunkX))
        {
            text.Note("chunk row", row.ChunkX, row.ChunkY, row.Revision, row.GeneratorVersion, Convert.ToHexString(row.Payload));
        }
    }

    // Two viewers, a stranger, and an input taken back in the middle of a smelt.
    private async Task ShareAsync(AuthoritativeWorld world, ScriptStage stage, int x, int y)
    {
        _ = await this.OpenAsync(world, stage, "smith", Smith, x, y).ConfigureAwait(false);
        _ = await this.OpenAsync(world, stage, "mate", Mate, x, y).ConfigureAwait(false);
        _ = await this.OpenAsync(world, stage, "stranger", Stranger, x, y).ConfigureAwait(false);
        await this.MoveAsync(world, stage, "stranger", Stranger, x, y, FurnaceSlot.Fuel, false, 0, 0, "coal").ConfigureAwait(false);
        await this.MoveAsync(world, stage, "mate", Mate, x, y, FurnaceSlot.Input, false, 0, 1, "copper_ore").ConfigureAwait(false);
        await this.MoveAsync(world, stage, "smith", Smith, x, y, FurnaceSlot.Fuel, false, 1, 0, "wood_plank").ConfigureAwait(false);
        stage.Step(2 * TestWorld.TickRate);
        await this.MoveAsync(world, stage, "mid", Smith, x, y, FurnaceSlot.Input, true, 0, 0, "copper_ore").ConfigureAwait(false);
        stage.Step(TestWorld.TickRate);
        this.NoteFurnace(world, "after mid-smelt take", x, y);
        this.NoteBag(world, Smith);
    }

    // Two planks pay for two smelts and there are five ores.
    private async Task RunDryAsync(AuthoritativeWorld world, ScriptStage stage, int x, int y)
    {
        await this.MoveAsync(world, stage, "dry", Smith, x, y, FurnaceSlot.Input, false, 0, 5, "copper_ore").ConfigureAwait(false);
        stage.Step(12 * TestWorld.TickRate);
        this.NoteFurnace(world, "out of fuel", x, y);
        await this.MoveAsync(world, stage, "out", Smith, x, y, FurnaceSlot.Output, true, 0, 0, "copper_ingot").ConfigureAwait(false);
        _ = await this.OpenAsync(world, stage, "mate", Mate, x, y, open: false).ConfigureAwait(false);
        this.NoteBag(world, Smith);
    }

    // The output has one place left: the smelt after it pauses until the stack is taken.
    private async Task FillTheOutputAsync(AuthoritativeWorld world, ScriptStage stage, int x, int y)
    {
        world.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        _ = delta!.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out FurnaceState furnace);
        furnace.OutputItemId = (ushort)_cast.Id("copper_ingot");
        furnace.OutputCount = 98;
        delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in furnace);
        _ = await this.OpenAsync(world, stage, "mate", Mate, x, y).ConfigureAwait(false);
        await this.MoveAsync(world, stage, "full", Smith, x, y, FurnaceSlot.Fuel, false, 2, 1, "coal").ConfigureAwait(false);
        stage.Step(12 * TestWorld.TickRate);
        this.NoteFurnace(world, "output full", x, y);
        await this.MoveAsync(world, stage, "full", Smith, x, y, FurnaceSlot.Output, true, 0, 0, "copper_ingot").ConfigureAwait(false);
        stage.Step(2 * TestWorld.TickRate);
        this.NoteFurnace(world, "resumed", x, y);
        this.NoteBag(world, Smith);
    }

    // A bag frozen by a trade moves nothing; the window of the furnace still opens.
    private async Task HoldABagAsync(AuthoritativeWorld world, ScriptStage stage, int x, int y)
    {
        ulong IdOf(ulong connection) => ScriptStage.State(world, connection).Session.PlayerNetworkId;
        WorldMutationOutcome asked = await stage.AnswerAsync(world.PlayerTrade.SubmitTradeRequestAsync(Mate, IdOf(Smith))).ConfigureAwait(false);
        WorldMutationOutcome answered = await stage.AnswerAsync(world.PlayerTrade.SubmitTradeRespondAsync(Smith, IdOf(Mate), accept: true)).ConfigureAwait(false);
        text.Note("trade", asked, answered);
        await this.MoveAsync(world, stage, "held", Smith, x, y, FurnaceSlot.Input, true, 0, 0, "copper_ore").ConfigureAwait(false);
        _ = await this.OpenAsync(world, stage, "held", Smith, x, y).ConfigureAwait(false);
        world.TradeTable.TryGet(Smith, out ActivePlayerTrade? session).Should().BeTrue("a trade holds the bag");
        WorldMutationOutcome left = await stage.AnswerAsync(world.PlayerTrade.SubmitTradeCommandAsync(
            Smith, session!.Id, PlayerTradeAction.Cancel, session.Agreement.Revision)).ConfigureAwait(false);
        text.Note("trade cancel", left);
        this.NoteFurnace(world, "held", x, y);
    }

    // Broken while two windows are open on a furnace with something in every slot: it is broken just before a sweep.
    private async Task DemolishAsync(AuthoritativeWorld world, ScriptStage stage, int x, int y)
    {
        await this.MoveAsync(world, stage, "again", Smith, x, y, FurnaceSlot.Fuel, false, 2, 1, "coal").ConfigureAwait(false);
        stage.Step(TestWorld.TickRate);
        this.NoteFurnace(world, "before demolition", x, y);
        while ((world.CurrentTick + 1) % 30UL != 0UL)
        {
            stage.Step(1);
        }

        text.Note("demolish", world.Building.DamageStructureFromMonster(x, y, 1_000_000f));
        text.Note("gone SendFurnaceStatus follows");
        stage.Step(TestWorld.TickRate);
        this.NoteFurnace(world, "gone", x, y);
        world.PlaceOwnedStructure(ScriptStage.State(world, Smith).SourceCharacter.Id, x, y, StructureKind.Furnace, StructureRotation.North)
            .Should().Be(BuildOutcomeCode.Ok);
        stage.Step(2);
        _ = await this.OpenAsync(world, stage, "rebuilt", Smith, x, y).ConfigureAwait(false);
    }

    private async Task RestartAsync(
        AuthoritativeWorld world, PersistenceStores stores, ScriptStage stage, int x, int y, CharacterRecord smith, CharacterRecord mate)
    {
        await this.MoveAsync(world, stage, "restart", Smith, x, y, FurnaceSlot.Input, false, 3, 0, "iron_ore").ConfigureAwait(false);
        await this.MoveAsync(world, stage, "restart", Smith, x, y, FurnaceSlot.Fuel, false, 2, 0, "coal").ConfigureAwait(false);
        stage.Step(3 * TestWorld.TickRate);
        this.NoteFurnace(world, "going down", x, y);
        text.Note("leave", world.LeaveWorld(Smith), world.LeaveWorld(Mate), world.LeaveWorld(Stranger));
        stage.Step(2);
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        await this.NoteRowsAsync(stores).ConfigureAwait(false);

        clock.Advance(TimeSpan.FromHours(3));
        AuthoritativeWorld next = this.CreateWorld(stores);
        Grant(next, smith, mate);
        await next.InitializeFromStoreAsync().ConfigureAwait(false);
        ScriptStage after = new(clock, next.StepFixedTick);
        this.NoteFurnace(next, "restarted", x, y);
        after.Step(2);
        CharacterRecord? saved = await stores.Characters.FindByIdAsync(smith.Id).ConfigureAwait(false);
        text.Note("enter", next.TryEnterWorld(Smith, saved! with { UpdatedAtUtc = smith.UpdatedAtUtc }));
        after.Step(2);
        _ = await this.OpenAsync(next, after, "back", Smith, x, y).ConfigureAwait(false);
        after.Step(10 * TestWorld.TickRate);
        this.NoteFurnace(next, "smelted on", x, y);
        await next.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        await this.NoteRowsAsync(stores).ConfigureAwait(false);
        this.NoteBag(next, Smith);
        text.Note("leave", next.LeaveWorld(Smith));
    }
}
