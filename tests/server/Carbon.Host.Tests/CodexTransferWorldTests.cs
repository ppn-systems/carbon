// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Items.Catalog;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The codex of a character who changes world while it is being written (ADR-079).</summary>
public sealed class CodexTransferWorldTests
{
    private const ulong Hero = 51UL;

    [Fact]
    public async Task Flush_OfTheWorldLeftBehind_NeverReplacesWhatTheNewWorldSaved()
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        GatedCodexStore codex = new();
        CodexTransferCache cache = new();
        AuthoritativeWorld left = await WorldAsync("overworld", database, stores, codex, cache).ConfigureAwait(true);
        AuthoritativeWorld entered = await WorldAsync("cavern", database, stores, codex, cache).ConfigureAwait(true);
        CharacterRecord hero = await CharacterAsync(database).ConfigureAwait(true);
        left.TryEnterWorld(Hero, hero).Status.Should().Be(OpStatus.Ok);
        await left.WaitForCodexHydrationAsync().ConfigureAwait(true);
        _ = Player(left).Codex.RecordMonsterKill(1);

        Task older = left.FlushDirtyPersistenceAsync();
        await codex.Held.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(true);
        left.LeaveWorld(Hero).Should().BeTrue();
        entered.TryEnterWorld(Hero, hero).Status.Should().Be(OpStatus.Ok);
        await entered.WaitForCodexHydrationAsync().ConfigureAwait(true);
        _ = Player(entered).Codex.RecordMonsterKill(2);
        Task newer = entered.FlushDirtyPersistenceAsync();
        _ = await Task.WhenAny(newer, Task.Delay(500)).ConfigureAwait(true);
        codex.Release();
        await older.ConfigureAwait(true);
        await newer.ConfigureAwait(true);

        PlayerCodexState stored = new();
        CodexBinaryCodec.DeserializeInto(codex.Rows[hero.Id], stored);
        stored.GetKillCount(2).Should().Be(1U);
        stored.GetKillCount(1).Should().Be(1U);
    }

    [Fact]
    public async Task Cache_DropsACharacterWhoIsInNoWorld_OnceTheStoreHasTheirCodex()
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        GatedCodexStore codex = new();
        codex.Release();
        CodexTransferCache cache = new();
        AuthoritativeWorld world = await WorldAsync("overworld", database, stores, codex, cache).ConfigureAwait(true);
        CharacterRecord hero = await CharacterAsync(database).ConfigureAwait(true);
        world.TryEnterWorld(Hero, hero).Status.Should().Be(OpStatus.Ok);
        await world.WaitForCodexHydrationAsync().ConfigureAwait(true);
        _ = Player(world).Codex.RecordMonsterKill(1);

        world.LeaveWorld(Hero).Should().BeTrue();
        cache.Count.Should().Be(1, "the store does not have it yet");
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        cache.Count.Should().Be(0);
        codex.Rows.Should().ContainKey(hero.Id);
    }

    private static PlayerState Player(AuthoritativeWorld world)
    {
        world.Players.TryGetByConnection(Hero, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    private static async Task<AuthoritativeWorld> WorldAsync(
        string id, TestDatabase database, PersistenceStores stores, ICodexStore codex, CodexTransferCache cache)
    {
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldId = id,
            WorldKind = WorldKind.TownHub,
            GeneratorKind = "town_hub",
            TileSize = 32f,
            TickRate = 30,
            ChunkDeltaStore = stores.ChunkDeltas,
            CharacterStore = database.Characters,
            CodexStore = codex,
            SharedCodexCache = cache,
            OutboundSink = new NullOutboundSink(),
            Logger = NullLogger.Instance,
            Time = new ManualClock(),
        });
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        return world;
    }

    private static async Task<CharacterRecord> CharacterAsync(TestDatabase database)
    {
        Guid account = Guid.NewGuid();
        (await database.Accounts.TryCreateAsync(new AccountRecord(account, "traveller", "TRAVELLER", Bytes32.Zero, [1], ManualClock.DefaultStart, false))
            .ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord record = new(
            Guid.NewGuid(), account, "Traveller", 1UL, default, 0f, 0f, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), ManualClock.DefaultStart);
        (await database.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
        return record;
    }

    /// <summary>A codex store whose first write waits to be released.</summary>
    private sealed class GatedCodexStore : ICodexStore
    {
        private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _writes;

        public Dictionary<Guid, CharacterCodexRecord> Rows { get; } = [];

        public Task Held => _held.Task;

        public void Release() => _ = _release.TrySetResult();

        public Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
            Task.FromResult(this.Rows.GetValueOrDefault(characterId));

        public async Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default)
        {
            if (Interlocked.Increment(ref _writes) == 1)
            {
                _held.SetResult();
                await _release.Task.ConfigureAwait(false);
            }

            this.Rows[record.CharacterId] = record;
        }
    }
}
