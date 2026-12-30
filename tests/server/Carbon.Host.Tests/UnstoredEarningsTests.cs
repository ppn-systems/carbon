// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Treasure;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>
/// A bag that left its world with a hunt (ADR-088) or a rift's day count (ADR-106) not stored is saved by no world until
/// that is.
/// </summary>
public sealed class UnstoredEarningsTests
{
    [Fact]
    public async Task Journey_WhenTheHuntIsNotStored_StoresTheBagInNoWorldUntilItIs()
    {
        using SavedBags bags = new();
        using DownTreasureStore treasure = new();
        JourneyWorlds worlds = await JourneyWorlds.StartAsync(configure: d => d with
        {
            CharacterStore = bags.Store,
            TreasureStore = treasure.Store,
        }).ConfigureAwait(true);
        AuthoritativeWorld overworld = worlds.World;
        Guid hero = worlds.Hero.SourceCharacter.Id;
        await worlds.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        treasure.Down = true;
        StartHunt(overworld, hero);
        bags.Clear();

        await worlds.BalloonUpAsync().ConfigureAwait(true);
        AuthoritativeWorld sky = worlds.World;
        sky.MarkPlayerDirtyForTransfer(JourneyWorlds.Conn);
        await FlushWithTheStoreDownAsync(worlds.Directory).ConfigureAwait(true);
        await FlushWithTheStoreDownAsync(worlds.Directory).ConfigureAwait(true);

        bags.CountOf(hero).Should().Be(0, "a bag without its map must not be stored before the hunt it paid for");

        treasure.Down = false;
        await worlds.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        await worlds.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        (await treasure.LoadAsync(hero).ConfigureAwait(true)).Should().NotBeNull();
        bags.CountOf(hero).Should().BePositive();
    }

    [Fact]
    public async Task Clear_WhenTheDaysCountIsNotStored_StoresNoBagUntilItIs()
    {
        using SavedBags bags = new();
        using DownRiftStore rift = new();
        using RiftWorldFixture f = new(rift.Store, characters: bags.Store);
        Hero[] party = f.Party("An", "Binh");
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        await f.StartAsync(party).ConfigureAwait(true);
        rift.Down = true;
        bags.Clear();

        f.Win(); // the members are taken home, which saves their records
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        party.Select(h => bags.CountOf(h.Record.Id)).Should().AllBeEquivalentTo(0, "the day's reward could be earned again");

        rift.Down = false;
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        party.Select(h => bags.CountOf(h.Record.Id)).Should().OnlyContain(n => n > 0);
    }

    [Fact]
    public async Task OwedGold_WhenTheDaysCountIsNotStored_IsPaidOnceItIs()
    {
        using DownRiftStore rift = new();
        using RiftWorldFixture f = new(rift.Store);
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party).ConfigureAwait(true);
        for (int room = 0; room < 3; room++)
        {
            f.ClearRoom();
        }

        CharacterRecord away = await f.DisconnectAsync(party[1]).ConfigureAwait(true);
        rift.Down = true;
        f.ClearRoom();
        Hero back = f.Join("Binh", away with { WorldId = "skyhaven" });
        f.StepSeconds(2);

        f.State(back).Wallet.Gold.Should().Be(away.Gold, "no wallet runs ahead of the day's count");

        rift.Down = false;
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.StepSeconds(2);

        f.State(back).Wallet.Gold.Should().BeGreaterThan(away.Gold);
    }

    [Fact]
    public async Task Leave_WithACountEarnedWhileASaveRuns_StoresNoBagInThatSave()
    {
        using SavedBags bags = new();
        using DownRiftStore rift = new();
        using RiftWorldFixture f = new(rift.Store, characters: bags.Store);
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party).ConfigureAwait(true);
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        rift.Down = true;
        bags.Clear();

        // The save is held in its store, after it collected, by a count that already waits.
        _ = f.Rift.RiftLedger.RecordClear(Guid.NewGuid(), 1, 1, 3);
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        rift.Hold = held;
        Task save = WorldProbe.Parts(f.Rift).Saves.SaveAsync(CancellationToken.None);
        await Eventually.CompletesAsync(rift.Entered.Task, "the save is in the store of counts").ConfigureAwait(true);
        _ = f.Rift.RiftLedger.RecordClear(party[1].Record.Id, 1, 1, 3);
        Task<RiftStatusSnapshot> leaving = f.SendAsync(party[1], WorldAsks.Rift.Leave);
        f.Step(3);
        held.SetResult();
        _ = await leaving.ConfigureAwait(true);
        await save.ConfigureAwait(true);

        bags.CountOf(party[1].Record.Id).Should().Be(0, "the leaver's count is not stored");
    }

    private static async Task FlushWithTheStoreDownAsync(WorldDirectory directory)
    {
        Func<Task> flush = () => directory.FlushDirtyPersistenceAsync();
        await flush.Should().ThrowAsync<Exception>().ConfigureAwait(true);
    }

    // What a used map leaves behind: a hunt that waits for its first save.
    private static void StartHunt(AuthoritativeWorld world, Guid characterId)
    {
        object flush = WorldProbe.Parts(world).HuntFlush;
        TreasureHuntLedger hunts = (TreasureHuntLedger)flush.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(TreasureHuntLedger))
            .GetValue(flush)!;
        (int x, int y) = world.SpawnTile;
        lock (WorldProbe.Gate(world))
        {
            hunts.UpsertLocked(new TreasureHuntRecord(characterId, 1, world.WorldId, x, y, x, y));
        }
    }

    private sealed class DownTreasureStore : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public DownTreasureStore()
        {
            _db.BeforeWriteHook = (_, _) =>
            {
                if (this.Down)
                {
                    throw new IOException("disk gone");
                }
            };
        }

        public TreasureHuntStore Store => _db.TreasureHunts;

        public bool Down { get; set; }

        public Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) => _db.TreasureHunts.LoadAsync(characterId, ct);

        public void Dispose() => _db.Dispose();
    }

    private sealed class DownRiftStore : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public DownRiftStore()
        {
            _db.BeforeWriteHook = (_, _) =>
            {
                if (this.Down)
                {
                    throw new IOException("disk gone");
                }
            };
            _db.AsyncWriteGate = async (_, _, ct) =>
            {
                if (this.Hold is { } hold)
                {
                    this.Hold = null;
                    this.Entered.SetResult();
                    await hold.Task.WaitAsync(ct).ConfigureAwait(false);
                }
            };
        }

        public RiftStore Store => _db.Rift;

        public bool Down { get; set; }

        /// <summary>Holds the next save until it is completed.</summary>
        public TaskCompletionSource? Hold { get; set; }

        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Dispose() => _db.Dispose();
    }
}
