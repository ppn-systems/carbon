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
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What each way into a new day leaves behind, with and without rows that are not stored yet. Recorded before the board
/// was parted (prompt 206).
/// </summary>
public sealed class BountyDayStartTests
{
    private const int TicksPerDay = 600 * TestWorld.TickRate;

    public enum Start
    {
        BoardOpened,
        ContractEnded,
        Kill,
        Entry,
    }

    // "day shown, turns used; rows of day 1 the store has once it can be written again".
    [Theory]
    [InlineData(Start.BoardOpened, false, "2,0;0:0:0 255:0:1")]
    [InlineData(Start.BoardOpened, true, "2,0;0:0:0 255:0:1")]
    [InlineData(Start.ContractEnded, false, "2,0;0:0:0 255:0:1")]
    [InlineData(Start.ContractEnded, true, "2,0;0:0:0 255:0:1")]
    [InlineData(Start.Kill, false, "2,0;0:0:0 255:0:1")]
    [InlineData(Start.Kill, true, "2,0;0:0:0 255:0:1")]
    [InlineData(Start.Entry, false, "2,0;0:0:0 255:0:1")]
    [InlineData(Start.Entry, true, "2,0;0:0:0 255:0:1")]
    public async Task NewDay(Start start, bool unsaved, string recorded)
    {
        SwitchableStore store = new();
        Hero hero = new(store);
        byte slot = 0;
        WorldBountyOutcome accepted = await hero.ActAsync(BountyActionKind.Accept, slot).ConfigureAwait(true);
        accepted.Status.Should().Be(OpStatus.Ok);
        ushort target = accepted.Entries[slot].TargetId;
        ushort required = accepted.Entries[slot].RequiredCount;

        store.Down = unsaved;
        if (start == Start.ContractEnded)
        {
            for (int i = 0; i < required; i++)
            {
                hero.Kill(target);
            }

            await hero.FlushAsync().ConfigureAwait(true);
        }
        else
        {
            (await hero.ActAsync(BountyActionKind.Abandon, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        }

        WorldProbe.Clock(hero.World).WindTo(TicksPerDay);
        switch (start)
        {
            case Start.ContractEnded:
                (await hero.ActAsync(BountyActionKind.Claim, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
                break;
            case Start.Kill:
                hero.Kill(target);
                break;
            case Start.Entry:
                await hero.ReenterAsync().ConfigureAwait(true);
                break;
            case Start.BoardOpened:
            default:
                break;
        }

        // The board is looked at before the store can be written again: a day that began has handed over its rows by now.
        WorldBountyOutcome board = await hero.ActAsync(BountyActionKind.Query).ConfigureAwait(true);
        store.Down = false;
        await hero.FlushAsync().ConfigureAwait(true);

        $"{board.DayNumber},{board.DailyTurnsUsed};{await store.DayOneAsync(hero.Id).ConfigureAwait(true)}".Should().Be(recorded);
    }

    // A store that can be switched off for writing.
    private sealed class SwitchableStore : IBountyStore
    {
        private readonly InMemoryBountyStore _inner = new();

        public bool Down { get; set; }

        public Task<IReadOnlyList<BountyProgressRecord>> LoadBoardAsync(Guid characterId, int today, CancellationToken ct = default) =>
            _inner.LoadBoardAsync(characterId, today, ct);

        public Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default) =>
            this.Down ? Task.FromException(new IOException("the store is down")) : _inner.UpsertAsync(record, ct);

        public Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default) => _inner.DeleteBeforeDayAsync(minDayNumber, ct);

        // "slot:state:progress" of the rows of day 1, without the stamp and the held rows.
        public async Task<string> DayOneAsync(Guid characterId)
        {
            IReadOnlyList<BountyProgressRecord> rows = await _inner.LoadBoardAsync(characterId, 1).ConfigureAwait(true);
            return string.Join(' ', rows.Where(r => r.SlotIndex is < 8 or 255).Select(r => $"{r.SlotIndex}:{(int)r.State}:{(r.SlotIndex < 8 && r.State == BountySlotState.Available ? 0 : r.Progress > 1 ? 9 : r.Progress)}"));
        }
    }

    private sealed class Hero
    {
        private const ulong Connection = 9UL;

        private readonly CharacterRecord _record;
        private readonly int _tileX;
        private readonly int _tileY;

        public Hero(IBountyStore store)
        {
            this.World = TestWorld.Create(new RecordingOutboundSink(), d => (d with
            {
                Entropy = new GameplayEntropy(TestGameplayEntropy.Key(1UL), 1UL, TestWorld.TickRate),
            }).WithBounties(store));
            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            _record = new CharacterRecord(
                this.Id, Guid.NewGuid(), "Hunter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
                Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(Connection, _record).Status.Should().Be(OpStatus.Ok);
            _tileX = (int)MathF.Floor(spawn.X / this.World.TileSize) + 1;
            _tileY = (int)MathF.Floor(spawn.Y / this.World.TileSize);
            this.World.Chunks.Buildings.ForcePlaceStructure(_tileX, _tileY, StructureKind.BountyBoard);
        }

        public Guid Id { get; } = new("6f1f6c2e-52a5-4c3b-9d8e-0f5f2b7a1c11");

        public AuthoritativeWorld World { get; }

        public Task<WorldBountyOutcome> ActAsync(BountyActionKind action, byte slot = 0) =>
            BountyRequests.AnswerAsync(this.World, this.World.Bounties.SubmitBountyActionAsync(Connection, action, slot, _tileX, _tileY));

        public void Kill(ushort archetypeId)
        {
            this.World.Players.TryGetByConnection(Connection, out PlayerState? state).Should().BeTrue();
            this.World.BountyCoordinator.OnMonsterKilledLocked(state!, archetypeId);
        }

        // A write that fails is left dirty, which is what the test is about.
        public async Task FlushAsync()
        {
            try
            {
                await this.World.BountyCoordinator.FlushDirtyAsync().ConfigureAwait(true);
            }
            catch (IOException)
            {
            }
        }

        public async Task ReenterAsync()
        {
            this.World.TrySnapshotAndLeaveForTransfer(Connection, out CharacterRecord? snapshot, out _, out _).Should().BeTrue();
            this.World.TryEnterWorld(Connection, snapshot!).Status.Should().Be(OpStatus.Ok);
            await this.World.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(true);
        }
    }
}
