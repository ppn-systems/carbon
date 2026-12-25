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
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>An accepted contract waits for its hunter, and every world counts the same day (ADR-077 D4).</summary>
public sealed class BountyContractWaitsTests
{
    [Fact]
    public async Task Contract_AcceptedOnDayFive_IsFinishedOnDaySeven_OverSignOutRestartAndJourney()
    {
        InMemoryBountyStore store = new();
        Server first = await Server.StartAsync(store, bootSalt: 1UL).ConfigureAwait(true);
        first.WindToDay(5);
        first.Enter(first.Home);
        (byte slot, BountyContractEntry accepted) = await first.AcceptHuntAsync(first.Home, kills: 2).ConfigureAwait(true);
        first.Kill(first.Home, accepted.TargetId);
        await first.SignOutAsync(first.Home).ConfigureAwait(true);

        Server second = await Server.StartAsync(store, bootSalt: 2UL).ConfigureAwait(true);
        second.Enter(second.Home);
        WorldBountyOutcome board = await second.ActAsync(second.Home, BountyActionKind.Query).ConfigureAwait(true);

        board.DayNumber.Should().Be(5);
        board.DailyTurnsUsed.Should().Be(1);
        board.Entries[slot].Should().Be(accepted with { CurrentCount = 1 });

        await second.TravelAsync(second.Home, second.Away).ConfigureAwait(true);
        second.WindToDay(7);
        for (int i = 1; i < accepted.RequiredCount; i++)
        {
            second.Kill(second.Away, accepted.TargetId);
        }

        (await second.ActAsync(second.Away, BountyActionKind.Query).ConfigureAwait(true))
            .Entries[slot].State.Should().Be(BountySlotState.Completed);
        WorldBountyOutcome claimed = await second.ActAsync(second.Away, BountyActionKind.Claim, slot).ConfigureAwait(true);

        claimed.Status.Should().Be(OpStatus.Ok);
        claimed.DayNumber.Should().Be(7);
        claimed.DailyTurnsUsed.Should().Be(0);
        claimed.Entries.Should().OnlyContain(e => e.State == BountySlotState.Available);
    }

    [Fact]
    public async Task FinishedContract_CollectedTwoDaysLater_IsPaidOnce()
    {
        Server s = await Server.StartAsync(new InMemoryBountyStore()).ConfigureAwait(true);
        s.WindToDay(5);
        s.Enter(s.Home);
        (byte slot, BountyContractEntry accepted) = await s.AcceptHuntAsync(s.Home, kills: 1).ConfigureAwait(true);
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            s.Kill(s.Home, accepted.TargetId);
        }

        s.WindToDay(7);
        WorldBountyOutcome board = await s.ActAsync(s.Home, BountyActionKind.Query).ConfigureAwait(true);
        board.DayNumber.Should().Be(5);
        board.Entries[slot].State.Should().Be(BountySlotState.Completed);

        WorldBountyOutcome claimed = await s.ActAsync(s.Home, BountyActionKind.Claim, slot).ConfigureAwait(true);
        WorldBountyOutcome again = await s.ActAsync(s.Home, BountyActionKind.Claim, slot).ConfigureAwait(true);

        claimed.Status.Should().Be(OpStatus.Ok);
        claimed.DayNumber.Should().Be(7);
        again.Status.Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task GivingUp_OnDaySeven_BringsTheBoardOfDaySeven()
    {
        Server s = await Server.StartAsync(new InMemoryBountyStore()).ConfigureAwait(true);
        s.WindToDay(5);
        s.Enter(s.Home);
        (byte slot, _) = await s.AcceptHuntAsync(s.Home, kills: 1).ConfigureAwait(true);
        s.WindToDay(7);

        WorldBountyOutcome given = await s.ActAsync(s.Home, BountyActionKind.Abandon, slot).ConfigureAwait(true);

        given.Status.Should().Be(OpStatus.Ok);
        given.DayNumber.Should().Be(7);
        given.DailyTurnsUsed.Should().Be(0);
        (await s.ActAsync(s.Home, BountyActionKind.Accept, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task ContractClaimedAfterARestart_DoesNotComeBackWhenItsDayNumberDoes()
    {
        InMemoryBountyStore store = new();
        Server first = await Server.StartAsync(store).ConfigureAwait(true);
        first.WindToDay(5);
        first.Enter(first.Home);
        (byte slot, BountyContractEntry accepted) = await first.AcceptHuntAsync(first.Home, kills: 1).ConfigureAwait(true);
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            first.Kill(first.Home, accepted.TargetId);
        }

        await first.SignOutAsync(first.Home).ConfigureAwait(true);
        Server second = await Server.StartAsync(store).ConfigureAwait(true);
        second.Enter(second.Home);
        (await second.ActAsync(second.Home, BountyActionKind.Claim, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        await second.SignOutAsync(second.Home).ConfigureAwait(true);

        second.WindToDay(5);
        second.Enter(second.Home);
        WorldBountyOutcome board = await second.ActAsync(second.Home, BountyActionKind.Query).ConfigureAwait(true);

        board.DayNumber.Should().Be(5);
        board.DailyTurnsUsed.Should().Be(0);
        board.Entries.Should().OnlyContain(e => e.State == BountySlotState.Available);
    }

    [Fact]
    public async Task TimeAddedInOneWorld_LeavesEveryBoardOnTheSameDay()
    {
        Server s = await Server.StartAsync(new InMemoryBountyStore()).ConfigureAwait(true);
        s.Enter(s.Home);
        WorldProbe.Environment(s.Home).AddTimeTicks(3L * Server.TicksPerDay, TestWorld.TickRate);

        WorldBountyOutcome home = await s.ActAsync(s.Home, BountyActionKind.Query).ConfigureAwait(true);
        await s.TravelAsync(s.Home, s.Away).ConfigureAwait(true);
        WorldBountyOutcome away = await s.ActAsync(s.Away, BountyActionKind.Query).ConfigureAwait(true);

        home.DayNumber.Should().Be(1);
        away.DayNumber.Should().Be(1);
    }

    [Fact]
    public async Task ClaimMadeWhileTheWriteOfTheCompletionFails_IsNotUndone()
    {
        FailingOnceStore store = new();
        Server s = await Server.StartAsync(store).ConfigureAwait(true);
        s.WindToDay(5);
        s.Enter(s.Home);
        (byte slot, BountyContractEntry accepted) = await s.AcceptHuntAsync(s.Home, kills: 1).ConfigureAwait(true);
        await s.Home.BountyCoordinator.FlushDirtyAsync().ConfigureAwait(true);
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            s.Kill(s.Home, accepted.TargetId);
        }

        TaskCompletionSource write = store.HoldNextWrite();
        Task completion = s.Home.BountyCoordinator.FlushDirtyAsync();
        s.WindToDay(7);
        Task<WorldBountyOutcome> claim = s.ActAsync(s.Home, BountyActionKind.Claim, slot);
        write.SetException(new IOException("the store is down"));

        await completion.Invoking(t => t).Should().ThrowAsync<IOException>().ConfigureAwait(true);
        (await claim.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        await s.SignOutAsync(s.Home).ConfigureAwait(true);
        Server next = await Server.StartAsync(store).ConfigureAwait(true);
        next.Enter(next.Home);

        WorldBountyOutcome again = await next.ActAsync(next.Home, BountyActionKind.Claim, slot).ConfigureAwait(true);

        again.Status.Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task HeldContract_AfterTheMonsterPoolChanged_KeepsItsTargetAndProgress()
    {
        InMemoryBountyStore store = new();
        Server first = await Server.StartAsync(store).ConfigureAwait(true);
        first.Enter(first.Home);
        (byte slot, BountyContractEntry accepted) = await first.AcceptHuntAsync(first.Home, kills: 2).ConfigureAwait(true);
        first.Kill(first.Home, accepted.TargetId);
        await first.SignOutAsync(first.Home).ConfigureAwait(true);
        Server second = await Server.StartAsync(store, bootSalt: 2UL).ConfigureAwait(true);
        second.UsePool(9999, store);
        second.Enter(second.Home);

        WorldBountyOutcome board = await second.ActAsync(second.Home, BountyActionKind.Query).ConfigureAwait(true);

        board.Entries[slot].TargetId.Should().Be(accepted.TargetId);
        board.Entries[slot].RequiredCount.Should().Be(accepted.RequiredCount);
        board.Entries[slot].CurrentCount.Should().Be(1);
    }

    [Fact]
    public async Task OpenOffers_CarryTheKindOfTheirSlot_NotTheHomeOfTheHiddenTarget()
    {
        InMemoryBountyStore store = new();
        Server s = await Server.StartAsync(store).ConfigureAwait(true);
        s.UsePool(9999, store);
        s.Enter(s.Home);

        WorldBountyOutcome board = await s.ActAsync(s.Home, BountyActionKind.Query).ConfigureAwait(true);

        board.Entries.Select(e => e.ObjectiveKind).Should()
            .Equal(board.Entries.Select(e => BountyTierCatalog.ForSlot(e.SlotIndex).ObjectiveKind));
    }

    [Fact]
    public void NewBoard_AfterARestart_IsRolledAnew()
    {
        BountyService first = Service(bootSalt: 1UL);
        BountyService second = Service(bootSalt: 2UL);
        Guid hero = new("6f1f6c2e-52a5-4c3b-9d8e-0f5f2b7a1c11");

        first.GetCharacterContracts(hero, 1).Should().Equal(Service(bootSalt: 1UL).GetCharacterContracts(hero, 1));
        first.GetCharacterContracts(hero, 1).Should().NotEqual(second.GetCharacterContracts(hero, 1));

        static BountyService Service(ulong bootSalt) =>
            new(new GameplayEntropy(TestGameplayEntropy.Key(1UL), bootSalt, TestWorld.TickRate), TestGameplayEntropy.Key(1UL), new InMemoryBountyStore());
    }

    // A store whose next write waits, and fails or succeeds as the test says.
    private sealed class FailingOnceStore : IBountyStore
    {
        private readonly InMemoryBountyStore _inner = new();
        private TaskCompletionSource? _next;

        public TaskCompletionSource HoldNextWrite() => _next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<BountyProgressRecord>> LoadBoardAsync(Guid characterId, int today, CancellationToken ct = default) =>
            _inner.LoadBoardAsync(characterId, today, ct);

        public async Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default)
        {
            if (Interlocked.Exchange(ref _next, null) is { } held)
            {
                await held.Task.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(true);
            }

            await _inner.UpsertAsync(record, ct).ConfigureAwait(true);
        }

        public Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default) => _inner.DeleteBeforeDayAsync(minDayNumber, ct);
    }

    // One run of a server: every world of the catalog over a bounty store that may outlive it.
    private sealed class Server
    {
        public const int TicksPerDay = 600 * TestWorld.TickRate;

        private const ulong Connection = 9UL;
        private static readonly Guid s_hero = new("6f1f6c2e-52a5-4c3b-9d8e-0f5f2b7a1c11");

        private CharacterRecord _hero = null!;

        private Server(WorldDirectory directory)
        {
            this.Directory = directory;
            this.Home = directory.Worlds.Single(w => w.WorldId == "overworld");
            this.Away = directory.Worlds.Single(w => w.WorldId == "skyhaven");
        }

        public WorldDirectory Directory { get; }

        public AuthoritativeWorld Home { get; }

        public AuthoritativeWorld Away { get; }

        public static async Task<Server> StartAsync(IBountyStore store, ulong bootSalt = 1UL)
        {
            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new NullOutboundSink()) with
            {
                BountyStore = store,
                Entropy = new GameplayEntropy(TestGameplayEntropy.Key(1UL), bootSalt, TestWorld.TickRate),
            });
            await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
            Server server = new(directory);
            Vector2 spawn = server.Home.DefaultSpawnWorldPosition;
            server._hero = new CharacterRecord(
                s_hero, Guid.NewGuid(), "Hunter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
                WorldId: "overworld");
            return server;
        }

        // Every monster of the pools is the one species, and it lives in the caverns.
        public void UsePool(ushort species, IBountyStore store)
        {
            BountyService service = new(
                new GameplayEntropy(TestGameplayEntropy.Key(1UL), 1UL, TestWorld.TickRate),
                new GameplayEntropy(TestGameplayEntropy.Key(1UL), 1UL, TestWorld.TickRate).BountyKey,
                store,
                new BountyBoardPolicy([species], [species], [1], [species], [362], 362));
            foreach (AuthoritativeWorld world in this.Directory.Worlds)
            {
                world.BountyCoordinator.SetBountyService(service);
            }
        }

        // The worlds tick together, so every clock is wound.
        public void WindToDay(int day)
        {
            foreach (AuthoritativeWorld world in this.Directory.Worlds)
            {
                WorldProbe.Clock(world).WindTo((ulong)(day - 1) * TicksPerDay);
            }
        }

        public void Enter(AuthoritativeWorld world)
        {
            Vector2 at = world.DefaultSpawnWorldPosition;
            world.TryEnterWorld(Connection, _hero with { WorldId = world.WorldId, PositionX = at.X, PositionY = at.Y })
                .Status.Should().Be(OpStatus.Ok);
        }

        public async Task SignOutAsync(AuthoritativeWorld world)
        {
            await world.BountyCoordinator.FlushDirtyAsync().ConfigureAwait(true);
            _hero = this.Leave(world);
        }

        public async Task TravelAsync(AuthoritativeWorld from, AuthoritativeWorld to)
        {
            _hero = this.Leave(from);
            this.Enter(to);
            await to.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(true);
        }

        public void Kill(AuthoritativeWorld world, ushort archetypeId)
        {
            world.Players.TryGetByConnection(Connection, out PlayerState? hunter).Should().BeTrue();
            world.BountyCoordinator.OnMonsterKilledLocked(hunter!, archetypeId);
        }

        // Accepts the first hunt that takes at least so many kills.
        public async Task<(byte Slot, BountyContractEntry Entry)> AcceptHuntAsync(AuthoritativeWorld world, int kills)
        {
            for (byte slot = 0; ; slot++)
            {
                WorldBountyOutcome outcome = await this.ActAsync(world, BountyActionKind.Accept, slot).ConfigureAwait(true);
                outcome.Status.Should().Be(OpStatus.Ok);
                if (outcome.Entries[slot].RequiredCount >= kills)
                {
                    return (slot, outcome.Entries[slot]);
                }

                _ = await this.ActAsync(world, BountyActionKind.Abandon, slot).ConfigureAwait(true);
            }
        }

        public async Task<WorldBountyOutcome> ActAsync(AuthoritativeWorld world, BountyActionKind action, byte slot = 0)
        {
            Vector2 at = world.DefaultSpawnWorldPosition;
            int x = (int)MathF.Floor(at.X / world.TileSize) + 1;
            int y = (int)MathF.Floor(at.Y / world.TileSize);
            world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.BountyBoard);
            return await BountyRequests.AnswerAsync(world, world.Bounties.SubmitBountyActionAsync(Connection, action, slot, x, y)).ConfigureAwait(true);
        }

        private CharacterRecord Leave(AuthoritativeWorld world)
        {
            world.TrySnapshotAndLeaveForTransfer(Connection, out CharacterRecord? snapshot, out _, out _).Should().BeTrue();
            return snapshot!;
        }
    }
}
