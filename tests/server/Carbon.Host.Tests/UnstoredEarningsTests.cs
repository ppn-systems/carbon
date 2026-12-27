// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Treasure;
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
        SavedBags bags = new();
        DownTreasureStore treasure = new();
        JourneyWorlds worlds = await JourneyWorlds.StartAsync(configure: d => d with
        {
            CharacterStore = bags.Store,
            TreasureStore = treasure,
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
        SavedBags bags = new();
        DownRiftStore rift = new();
        using RiftWorldFixture f = new(rift, characters: bags.Store);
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
        DownRiftStore rift = new();
        using RiftWorldFixture f = new(rift);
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

    private sealed class DownTreasureStore : ITreasureHuntStore
    {
        private readonly InMemoryTreasureHuntStore _inner = new();

        public bool Down { get; set; }

        public Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) => _inner.LoadAsync(characterId, ct);

        public Task UpsertAsync(TreasureHuntRecord record, CancellationToken ct = default) =>
            this.Down ? Task.FromException(new IOException("disk gone")) : _inner.UpsertAsync(record, ct);

        public Task DeleteAsync(Guid characterId, CancellationToken ct = default) => _inner.DeleteAsync(characterId, ct);
    }

    private sealed class DownRiftStore : IRiftStore
    {
        private readonly InMemoryRiftStore _inner = new();

        public bool Down { get; set; }

        public Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default) => _inner.LoadAsync(characterId, ct);

        public Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default) =>
            this.Down ? Task.FromException(new IOException("disk gone")) : _inner.SaveAsync(characterId, progress, ct);
    }
}
