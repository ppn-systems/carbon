// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Economy;
using Carbon.Host.Lifecycle;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// What a player owns while it is on its way to the store: a trade whose save is refused, saves held by a vault through a
/// death and a departure, waystones and who may use them, a recall by scroll from a full bag, a traveller who leaves with
/// an exchange unsaved, and a stop with a held character.
/// </summary>
internal sealed class KeepingScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Ann = 5001UL;
    private const ulong Bo = 5002UL;
    private const ulong Cy = 5003UL;

    private readonly ScriptCast _cast = new(clock, economy, scene: 12);
    private readonly ServiceTranscriptSink _services = new(text);

    public async Task PlayAsync(ICollection<string> marks)
    {
        ScriptCharacterStore characters = new(text);
        WorldDirectory directory = TestWorld.CreateDirectory(text, d => d with
        {
            RiftStore = new InMemoryRiftStore(),
            CharacterStore = characters.Store,
            WorldRows = new InMemoryWorldRowsStore(characters: characters.Store),
            Economy = economy,
            NameMask = new ChatProfanityMask(["bad"]),
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(339UL),
            Time = clock,
        });
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(false);
        directory.Shared.Notices.Set(new ScriptNotices(_services));
        ScriptStage stage = new(clock, directory.StepFixedTick, answered: _services.Flush);
        _ = directory.TryGetWorld("overworld", out AuthoritativeWorld? found);
        AuthoritativeWorld wild = found!;
        Vector2 stand = wild.DefaultSpawnWorldPosition + new Vector2(90f * 32f, 0f);
        int x = (int)MathF.Floor(stand.X / 32f);
        int y = (int)MathF.Floor(stand.Y / 32f);
        for (int ty = y - 6; ty <= y + 6; ty++)
        {
            for (int tx = x - 8; tx <= x + 20; tx++)
            {
                wild.Chunks.LayTile(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        CharacterRecord ann = _cast.Character(
            "Ann", "overworld", ScriptStage.Centre(x, y), 500L, (0, _cast.Item("home_recall_scroll")), (1, _cast.Item("wood_log", 40)));
        CharacterRecord bo = _cast.Character("Bo", "overworld", ScriptStage.Centre(x + 1, y), 500L, (0, _cast.Item("wood_log", 10)));
        CharacterRecord cy = _cast.Character("Cy", "overworld", ScriptStage.Centre(x, y + 1), 300L, (0, _cast.Item("home_recall_scroll", 2)));
        text.Note("enter", directory.TryEnterWorld(Ann, ann));
        text.Note("enter", directory.TryEnterWorld(Bo, bo));
        text.Note("enter", directory.TryEnterWorld(Cy, cy));
        stage.Step(2 * TestWorld.TickRate);
        await this.FlushAsync(directory, "settled").ConfigureAwait(false);

        await this.TradeAsync(wild, stage, Ann, Bo, 1, 5).ConfigureAwait(false);
        characters.RefuseNext();
        await this.FlushAsync(directory, "trade refused").ConfigureAwait(false);
        await this.FlushAsync(directory, "trade retried").ConfigureAwait(false);

        await this.HeldAsync(directory, wild, stage, bo).ConfigureAwait(false);
        await this.WaystonesAsync(directory, wild, stage, ann, x, y).ConfigureAwait(false);
        await this.TravelWithExchangeAsync(directory, wild, characters, stage).ConfigureAwait(false);
        await this.RefusedRecallAsync(directory, wild, stage).ConfigureAwait(false);
        await this.StopAsync(directory, characters, cy).ConfigureAwait(false);

        foreach (string mark in (string[])
            [
                "traded 15", "traded 3", "trade refused unsaved", "held death", "held leaver stored", "rename Invalid", "rename Ok",
                "stranger rename Forbidden", "stranger travel NotFound", "rename OutOfRange", "recalled to \"skyhaven\"",
                "full bag scroll", "stopped with held Stopped",
            ])
        {
            marks.Add(mark);
        }
    }

    private async Task FlushAsync(WorldDirectory directory, string step)
    {
        try
        {
            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
            text.Note($"{step} saved", directory.CountUnsaved());
        }
        catch (IOException refused)
        {
            text.Note($"{step} unsaved {refused.Message}", directory.CountUnsaved());
        }

        _services.Flush();
    }

    private async Task TradeAsync(AuthoritativeWorld wild, ScriptStage stage, ulong from, ulong to, ushort slot, ushort logs)
    {
        ulong IdOf(ulong connection) => ScriptStage.State(wild, connection).Session.PlayerNetworkId;
        uint Session() => wild.TradeTable.TryGet(from, out ActivePlayerTrade? session) ? session.Id : 0U;
        uint Revision() => wild.TradeTable.TryGet(from, out ActivePlayerTrade? session) ? session.Agreement.Revision : 0U;

        async Task RunAsync(ValueTask<WorldMutationOutcome> pending)
        {
            WorldMutationOutcome outcome = await stage.AnswerAsync(pending).ConfigureAwait(false);
            text.Note($"trade {(PlayerTradeResult)outcome.Revision}", outcome.Status);
        }

        stage.Step(61 * TestWorld.TickRate); // the request limit of a minute
        await RunAsync(wild.PlayerTrade.SubmitTradeRequestAsync(from, IdOf(to))).ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeRespondAsync(to, IdOf(from), accept: true)).ConfigureAwait(false);
        uint id = Session();
        await RunAsync(wild.PlayerTrade.SubmitTradeOfferAsync(from, id, 25L, [slot], [(ushort)_cast.Id("wood_log")], [logs])).ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(from, id, PlayerTradeAction.Lock, Revision())).ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(to, id, PlayerTradeAction.Lock, Revision())).ConfigureAwait(false);
        stage.Step(3 * TestWorld.TickRate);
        await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(from, id, PlayerTradeAction.Confirm, Revision())).ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(to, id, PlayerTradeAction.Confirm, Revision())).ConfigureAwait(false);
        stage.Step(1);
        text.Note($"traded {ScriptStage.State(wild, to).Inventory.CountItem(_cast.Id("wood_log"))}");
    }

    private void NoteBag(AuthoritativeWorld world, ulong connection) => ScriptNotes.Bag(text, world, connection);

    // A vault holds Bo's saves: a death drops none of the gold, and what Bo leaves with is stored once the hold ends.
    private async Task HeldAsync(WorldDirectory directory, AuthoritativeWorld wild, ScriptStage stage, CharacterRecord bo)
    {
        wild.HoldSaves(bo.Id, hold: true);
        JourneyPlan stone = new(JourneyKind.Waystone, JourneyGoal.Home, 0UL, string.Empty, null);
        text.Note("held", wild.IsBagLocked(Bo), wild.Features.Journeys.Begin(Bo, in stone), ScriptStage.State(wild, Bo).Journey is null);
        WorldProbe.Kill(wild, ScriptStage.State(wild, Bo));
        stage.Step(2);
        text.Note("held death", ScriptStage.State(wild, Bo).Wallet.Gold);
        await this.FlushAsync(directory, "held").ConfigureAwait(false);
        ValueTask<WorldMutationOutcome> respawn = directory.SubmitRespawnAsync(Bo, RespawnMode.Sanctuary);
        text.Note("held respawn", await stage.AnswerAsync(respawn).ConfigureAwait(false), directory.ResolveForConnection(Bo).WorldId);
        text.Note("leave", directory.LeaveWorld(Bo));
        stage.Step(2);
        await this.FlushAsync(directory, "held leaver").ConfigureAwait(false);
        wild.HoldSaves(bo.Id, hold: false);
        await this.FlushAsync(directory, "held leaver stored").ConfigureAwait(false);
    }

    private async Task WaystonesAsync(
        WorldDirectory directory, AuthoritativeWorld wild, ScriptStage stage, CharacterRecord ann, int x, int y)
    {
        ulong owner = StructureOwners.OwnerIdOf(ann.Id);
        foreach (int stoneX in (int[])[x + 2, x + 16])
        {
            wild.Chunks.Buildings.ForcePlaceStructure(stoneX, y, StructureKind.Waystone);
            wild.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(stoneX), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta);
            delta!.Buildings.SetStructureRecord(
                Chunk2D.ToLocalCoord(stoneX), Chunk2D.ToLocalCoord(y), new StructureRecord(owner, 0, 0, StructureRotation.North, StructureKind.None));
            text.Note("waystone", wild.Chunks.ImportDelta(delta));
        }

        async Task<WaystoneListOutcome> CommandAsync(string label, ulong who, WorldAsks.Waystone kind, int stoneX, string name = "")
        {
            ValueTask<WaystoneListOutcome> pending = directory.SubmitWaystoneCommandAsync(who, kind, stoneX, y, name);
            WaystoneListOutcome outcome = await stage.AnswerAsync(pending).ConfigureAwait(false);
            text.Note($"{label} {outcome.Status}", outcome.Entries?.ToArray());
            return outcome;
        }

        await CommandAsync("list", Ann, WorldAsks.Waystone.List, x + 2).ConfigureAwait(false);
        await CommandAsync("rename", Ann, WorldAsks.Waystone.Rename, x + 2, "bad").ConfigureAwait(false);
        await CommandAsync("rename", Ann, WorldAsks.Waystone.Rename, x + 2, "My Farm").ConfigureAwait(false);
        await CommandAsync("rename", Ann, WorldAsks.Waystone.Rename, x + 16, "far").ConfigureAwait(false);
        await CommandAsync("rename", Ann, WorldAsks.Waystone.Rename, x + 3, "grass").ConfigureAwait(false);
        WaystoneListOutcome named = await CommandAsync("rename", Ann, WorldAsks.Waystone.Rename, x + 2, "farm2").ConfigureAwait(false);
        await CommandAsync("stranger rename", Cy, WorldAsks.Waystone.Rename, x + 2, "mine").ConfigureAwait(false);
        await CommandAsync("stranger list", Cy, WorldAsks.Waystone.List, x + 2).ConfigureAwait(false);
        ulong stone = named.Entries![0].Id;
        WorldTransferOutcome stranger = await directory.SubmitPortalInteractAsync(
            Cy, WorldPortalTargets.WaystoneTravelPrefix + stone.ToString(CultureInfo.InvariantCulture), x + 2, y).ConfigureAwait(false);
        text.Note($"stranger travel {stranger.Status}", stranger);
        WorldTransferOutcome away = await directory.SubmitPortalInteractAsync(
            Ann, WorldPortalTargets.WaystoneTravelPrefix + stone.ToString(CultureInfo.InvariantCulture), x + 16, y).ConfigureAwait(false);
        text.Note($"travel out of reach {away.Status}", away);
        stage.Step(2);
    }

    // Cy trades and recalls to town before any save: the exchange goes with the traveller, and the store refuses it once.
    private async Task TravelWithExchangeAsync(
        WorldDirectory directory, AuthoritativeWorld wild, ScriptCharacterStore characters, ScriptStage stage)
    {
        await this.TradeAsync(wild, stage, Ann, Cy, 1, 3).ConfigureAwait(false);
        this.NoteBag(wild, Cy);
        characters.RefuseNext();
        text.Note("select", wild.TrySelectHotbarSlot(Cy, 0));
        text.Note("recall", wild.EnqueueAttackInput(Cy, 0UL, ScriptStage.Position(wild, Cy), 0));
        stage.Step(JourneySteps.LongestTicks);
        AuthoritativeWorld now = directory.ResolveForConnection(Cy);
        text.Note("recalled to", now.WorldId);
        this.NoteBag(now, Cy);
        await this.FlushAsync(directory, "travelled").ConfigureAwait(false);
        await this.FlushAsync(directory, "travelled again").ConfigureAwait(false);
    }

    // The bag fills while the journey is being refused, so the scroll comes to lie at the feet.
    private async Task RefusedRecallAsync(WorldDirectory directory, AuthoritativeWorld wild, ScriptStage stage)
    {
        ItemSlot sword = _cast.Item("wood_sword");
        wild.SetHomeRecallCallback(_ =>
        {
            InventoryContainer bag = ScriptStage.State(wild, Ann).Inventory;
            for (int slot = 0; slot < PlayerInventoryLayout.BagLimit; slot++)
            {
                if (bag.GetSlot(slot).IsEmpty)
                {
                    bag.SetSlot(slot, sword with { InstanceId = (ulong)slot + 1UL });
                }
            }

            return Task.FromResult(WorldTransferOutcome.Failed(OpStatus.Conflict));
        });
        text.Note("select", wild.TrySelectHotbarSlot(Ann, 0));
        text.Note("recall", wild.EnqueueAttackInput(Ann, 0UL, ScriptStage.Position(wild, Ann), 0));
        stage.Step(JourneySteps.LongestTicks);
        text.Note("full bag scroll", wild.LyingLoot.Entries.Count(e => e.Item.ItemId == _cast.Id("home_recall_scroll")));
        this.NoteBag(wild, Ann);
        await this.FlushAsync(directory, "refused recall").ConfigureAwait(false);
    }

    // The last save of a stop leaves a held character out.
    private async Task StopAsync(WorldDirectory directory, ScriptCharacterStore characters, CharacterRecord cy)
    {
        AuthoritativeWorld wild = directory.ResolveForConnection(Cy);
        wild.HoldSaves(cy.Id, hold: true);
        AuthoritativeWorld overworld = directory.ResolveForConnection(Ann);
        ScriptStage.Move(overworld, Ann, ScriptStage.Position(overworld, Ann) + new Vector2(64f, 0f));
        text.Note("leave", directory.LeaveWorld(Cy));
        _services.Flush();
        text.Note("stopping", directory.CountUnsaved());
        characters.RefuseNext();
        WorldTickRunner runner = new(
            directory, NullLogger<WorldTickRunner>.Instance, static () => { }, flushEveryTicks: null,
            lastSave: new ShutdownSave(directory, NullLogger<WorldTickRunner>.Instance, delay: TimeSpan.FromMilliseconds(1)));
        WorldTickStopReason reason = await runner.RunAsync(new CancellationToken(canceled: true)).ConfigureAwait(false);
        _services.Flush();
        text.Note($"stopped with held {reason}", directory.CountUnsaved());
        wild.HoldSaves(cy.Id, hold: false);
        await this.FlushAsync(directory, "after the stop").ConfigureAwait(false);
    }
}
