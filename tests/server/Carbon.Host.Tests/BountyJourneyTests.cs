// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>A bounty contract follows its character between worlds, also while the store is slow or down.</summary>
public sealed class BountyJourneyTests
{
    private const ulong Connection = 9UL;

    [Fact]
    public async Task Contract_AcrossAJourneyAndBack_CountsEveryKillAndPaysOnce()
    {
        Journey j = await Journey.StartAsync().ConfigureAwait(true);
        BountyContractEntry accepted = await j.AcceptAsync(j.Home).ConfigureAwait(true);
        j.Kill(j.Home, accepted.TargetId);

        // A regular save is under way when the traveller leaves.
        j.Store.Hold();
        Task save = j.Home.BountyCoordinator.FlushDirtyAsync();
        Task flush = await j.TravelAsync(j.Home, j.Away).ConfigureAwait(true);

        (await j.EntryAsync(j.Away).ConfigureAwait(true)).CurrentCount.Should().Be(1);
        j.Store.Failing = true;
        j.Store.Release();
        await save.Awaiting(t => t).Should().ThrowAsync<IOException>().ConfigureAwait(true);
        await flush.Awaiting(t => t).Should().ThrowAsync<IOException>().ConfigureAwait(true);

        for (int i = 1; i < accepted.RequiredCount; i++)
        {
            j.Kill(j.Away, accepted.TargetId);
        }

        (await j.EntryAsync(j.Away).ConfigureAwait(true)).State.Should().Be(BountySlotState.Completed);
        long gold = j.Gold(j.Away);
        (await j.ClaimAsync(j.Away).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        long paid = j.Gold(j.Away) - gold;
        paid.Should().Be(j.Reward);

        Task back = await j.TravelAsync(j.Away, j.Home).ConfigureAwait(true);
        await back.Awaiting(t => t).Should().ThrowAsync<IOException>().ConfigureAwait(true);
        (await j.EntryAsync(j.Home).ConfigureAwait(true)).State.Should().Be(BountySlotState.Available);
        (await j.ClaimAsync(j.Home).ConfigureAwait(true)).Status.Should().Be(OpStatus.Conflict);
        j.Gold(j.Home).Should().Be(gold + paid);

        j.Store.Failing = false;
        await j.Home.BountyCoordinator.FlushDirtyAsync().ConfigureAwait(true);
        (await j.SavedSlotAsync().ConfigureAwait(true)).State.Should().Be(BountySlotState.Available);
    }

    [Fact]
    public async Task Contract_ClaimedElsewhereAfterASaveTookItsMarks_IsNotPaidAgainAtHome()
    {
        Journey j = await Journey.StartAsync().ConfigureAwait(true);
        BountyContractEntry accepted = await j.AcceptAsync(j.Home).ConfigureAwait(true);
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            j.Kill(j.Home, accepted.TargetId);
        }

        // The traveller is gone when the regular save runs, before the journey's own save.
        CharacterRecord snapshot = j.Leave(j.Home);
        await j.Home.BountyCoordinator.FlushDirtyAsync().ConfigureAwait(true);
        j.Enter(j.Away, snapshot);
        await j.Away.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(true);
        (await j.ClaimAsync(j.Away).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        long gold = j.Gold(j.Away);

        Task back = await j.TravelAsync(j.Away, j.Home).ConfigureAwait(true);
        await back.ConfigureAwait(true);

        (await j.ClaimAsync(j.Home).ConfigureAwait(true)).Status.Should().Be(OpStatus.Conflict);
        j.Gold(j.Home).Should().Be(gold);
    }

    [Fact]
    public async Task Contract_AfterAJourneyThatFailed_KeepsWhatWasNotSaved()
    {
        Journey j = await Journey.StartAsync().ConfigureAwait(true);
        BountyContractEntry accepted = await j.AcceptAsync(j.Home).ConfigureAwait(true);
        j.Kill(j.Home, accepted.TargetId);

        j.Store.Hold();
        Task save = j.Home.BountyCoordinator.FlushDirtyAsync();
        j.Enter(j.Home, j.Leave(j.Home));

        (await j.EntryAsync(j.Home).ConfigureAwait(true)).CurrentCount.Should().Be(1);
        j.Store.Release();
        await save.ConfigureAwait(true);
    }

    [Fact]
    public async Task Kill_AfterABoardRequestWhoseLoadFailedAndARelog_Counts()
    {
        Journey j = await Journey.StartAsync().ConfigureAwait(true);
        BountyContractEntry accepted = await j.AcceptAsync(j.Home).ConfigureAwait(true);
        CharacterRecord snapshot = j.Leave(j.Home);
        j.Store.LoadFailing = true;
        j.Enter(j.Home, snapshot);
        await j.Home.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(true);
        WorldBountyOutcome unread = await j.QueryAsync(j.Home).ConfigureAwait(true);
        unread.Status.Should().Be(OpStatus.NotFound);
        unread.Entries.Should().BeEmpty();

        j.Store.LoadFailing = false;
        j.Enter(j.Home, j.Leave(j.Home));
        await j.Home.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(true);
        j.Kill(j.Home, accepted.TargetId);

        (await j.EntryAsync(j.Home).ConfigureAwait(true)).CurrentCount.Should().Be(1);
    }

    [Fact]
    public async Task BoardRequest_WaitingForTheLoadWhileItsPlayerLeaves_Ends()
    {
        Journey j = await Journey.StartAsync().ConfigureAwait(true);
        CharacterRecord snapshot = j.Leave(j.Home);
        j.Store.HoldLoads();
        j.Enter(j.Home, snapshot);
        Task<WorldBountyOutcome> request = j.QueryAsync(j.Home);

        _ = j.Leave(j.Home);
        j.Store.ReleaseLoads();

        WorldBountyOutcome answer = await request.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(true);
        answer.Status.Should().Be(OpStatus.NotFound);
    }

    [Theory]
    [InlineData(BountyActionKind.Query)]
    [InlineData(BountyActionKind.Accept)]
    public async Task BoardRequest_WhileTheLoadFails_IsAnsweredAndWorksOnceItRecovers(BountyActionKind action)
    {
        Journey j = await Journey.StartAsync().ConfigureAwait(true);
        CharacterRecord snapshot = j.Leave(j.Home);
        j.Store.LoadFailing = true;
        j.Enter(j.Home, snapshot);
        await j.Home.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(true);

        WorldBountyOutcome refused = await j.RequestAsync(j.Home, action).ConfigureAwait(true);

        refused.Status.Should().Be(OpStatus.NotFound);
        refused.Entries.Should().BeEmpty();
        j.Store.LoadFailing = false;
        (await j.RequestAsync(j.Home, BountyActionKind.Query).ConfigureAwait(true)).Entries[0].State
            .Should().Be(BountySlotState.Available, "nothing ran while the board could not be read");
        (await j.RequestAsync(j.Home, action).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    private sealed class Journey
    {
        private readonly Guid _heroId = new("6f1f6c2e-52a5-4c3b-9d8e-0f5f2b7a1c11");
        private byte _slot;

        public HeldBountyStore Store { get; } = new();

        public int Reward { get; private set; }

        public AuthoritativeWorld Home { get; private set; } = null!;

        public AuthoritativeWorld Away { get; private set; } = null!;

        public static async Task<Journey> StartAsync()
        {
            Journey j = new();
            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new NullOutboundSink()) with
            {
                BountyStore = j.Store,
                Entropy = TestGameplayEntropy.Create(1UL),
            });
            j.Home = directory.Worlds.Single(w => w.WorldId == "overworld");
            j.Away = directory.Worlds.Single(w => w.WorldId == "skyhaven");

            Vector2 spawn = j.Home.DefaultSpawnWorldPosition;
            j.Enter(j.Home, new CharacterRecord(
                j._heroId, Guid.NewGuid(), "Hunter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
                WorldId: "overworld"));
            await j.Home.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(true);
            return j;
        }

        // Accepts the first hunting contract that pays gold and takes more than one kill. The board keeps the reward
        // secret until the claim, so the roll is read with the same key as the worlds'.
        public async Task<BountyContractEntry> AcceptAsync(AuthoritativeWorld world)
        {
            BountyService rolls = new(TestGameplayEntropy.Create(1UL), TestGameplayEntropy.Create(1UL).BountyKey, new InMemoryBountyStore());
            for (byte slot = 0; ; slot++)
            {
                WorldBountyOutcome outcome = await this.ActAsync(world, BountyActionKind.Accept, slot).ConfigureAwait(true);
                BountyContractEntry entry = outcome.Entries[slot];
                int gold = rolls.GetCharacterContracts(_heroId, 1, outcome.DailyTurnsUsed)[slot].RewardGold;
                if (entry.ObjectiveKind != BountyObjectiveKind.DeliverMaterial && gold > 0 && entry.RequiredCount > 1)
                {
                    _slot = slot;
                    this.Reward = gold;
                    return entry;
                }

                _ = await this.ActAsync(world, BountyActionKind.Abandon, slot).ConfigureAwait(true);
            }
        }

        public async Task<BountyContractEntry> EntryAsync(AuthoritativeWorld world) =>
            (await this.ActAsync(world, BountyActionKind.Query, _slot).ConfigureAwait(true)).Entries[_slot];

        public Task<WorldBountyOutcome> RequestAsync(AuthoritativeWorld world, BountyActionKind action) => this.ActAsync(world, action, 0);

        public Task<WorldBountyOutcome> QueryAsync(AuthoritativeWorld world) => this.ActAsync(world, BountyActionKind.Query, _slot);

        public Task<WorldBountyOutcome> ClaimAsync(AuthoritativeWorld world) => this.ActAsync(world, BountyActionKind.Claim, _slot);

        public void Kill(AuthoritativeWorld world, ushort archetypeId) =>
            world.BountyCoordinator.OnMonsterKilledLocked(Player(world), archetypeId);

        public long Gold(AuthoritativeWorld world) => Player(world).Wallet.Gold;

        public CharacterRecord Leave(AuthoritativeWorld world)
        {
            world.TrySnapshotAndLeaveForTransfer(Connection, out CharacterRecord? snapshot, out _, out _).Should().BeTrue();
            return snapshot!;
        }

        public void Enter(AuthoritativeWorld world, CharacterRecord record)
        {
            Vector2 at = world.DefaultSpawnWorldPosition;
            world.TryEnterWorld(Connection, record with { WorldId = world.WorldId, PositionX = at.X, PositionY = at.Y })
                .Status.Should().Be(OpStatus.Ok);
        }

        // Leaves one world and enters the other, and hands back the save the left world then makes of the traveller.
        public async Task<Task> TravelAsync(AuthoritativeWorld from, AuthoritativeWorld to)
        {
            CharacterRecord snapshot = this.Leave(from);
            this.Enter(to, snapshot);
            await to.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(true);
            return from.FlushTransferredPlayerAsync(snapshot);
        }

        public async Task<BountyProgressRecord> SavedSlotAsync() =>
            (await this.Store.LoadBoardAsync(_heroId, 1).ConfigureAwait(true)).Single(r => r.SlotIndex == _slot);

        private static PlayerState Player(AuthoritativeWorld world)
        {
            world.Players.TryGetByConnection(Connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        private async Task<WorldBountyOutcome> ActAsync(AuthoritativeWorld world, BountyActionKind action, byte slot)
        {
            Vector2 at = world.DefaultSpawnWorldPosition;
            int x = (int)MathF.Floor(at.X / world.TileSize) + 1;
            int y = (int)MathF.Floor(at.Y / world.TileSize);
            world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.BountyBoard);
            return await BountyRequests.AnswerAsync(world, world.Bounties.SubmitBountyActionAsync(Connection, action, slot, x, y)).ConfigureAwait(false);
        }
    }

    /// <summary>A bounty store whose writes can be made to wait, and to fail.</summary>
    private sealed class HeldBountyStore : IBountyStore
    {
        private readonly InMemoryBountyStore _inner = new();
        private TaskCompletionSource? _held;
        private TaskCompletionSource? _heldLoads;

        public bool Failing { get; set; }

        public bool LoadFailing { get; set; }

        public void HoldLoads() => _heldLoads = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void ReleaseLoads()
        {
            TaskCompletionSource? held = _heldLoads;
            _heldLoads = null;
            held?.SetResult();
        }

        public void Hold() => _held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release()
        {
            TaskCompletionSource? held = _held;
            _held = null;
            held?.SetResult();
        }

        public async Task<IReadOnlyList<BountyProgressRecord>> LoadBoardAsync(Guid characterId, int today, CancellationToken ct = default)
        {
            if (_heldLoads is { } held)
            {
                await held.Task.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(true);
            }

            return this.LoadFailing
                ? throw new IOException("the store is down")
                : await _inner.LoadBoardAsync(characterId, today, ct).ConfigureAwait(true);
        }

        public async Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default)
        {
            if (_held is { } held)
            {
                await held.Task.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(true);
            }

            if (this.Failing)
            {
                throw new IOException("the store is down");
            }

            await _inner.UpsertAsync(record, ct).ConfigureAwait(true);
        }

        public Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default) => _inner.DeleteBeforeDayAsync(minDayNumber, ct);
    }
}
