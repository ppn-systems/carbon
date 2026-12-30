// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A codex store that fails loses nothing of a character's codex (ADR-079).</summary>
public sealed class CodexStoreTroubleTests
{
    private const ulong Hero = 61UL;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Codex_LoadFailingTwiceAndSaveFailingOnce_LosesNothing(bool leavesBeforeTheSave)
    {
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Alda", 1UL, default, 0f, 0f, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch);
        PlayerCodexState before = new();
        _ = before.RecordMonsterKill(134);
        _ = before.TryDiscoverItem(999);
        using TroubledStore store = new(CodexBinaryCodec.Serialize(hero.Id, before)) { FailingLoads = 2, FailingSaves = 1 };
        AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with { CodexStore = store.Store });

        world.TryEnterWorld(Hero, hero).Status.Should().Be(OpStatus.Ok);
        await world.WaitForCodexHydrationAsync().ConfigureAwait(true);
        world.Players.TryGetByConnection(Hero, out PlayerState? player).Should().BeTrue();
        _ = player!.Codex.RecordMonsterKill(134);
        _ = player.Codex.TryDiscoverItem(201);

        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        store.Loads.Should().Be(2, "entry and the first flush both failed");
        store.Saves.Should().Be(0, "a codex never read is not written over the stored one");

        if (leavesBeforeTheSave)
        {
            world.LeaveWorld(Hero).Should().BeTrue();
        }

        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        store.Saves.Should().Be(1, "the save was tried and failed");
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        PlayerCodexState saved = new();
        CodexBinaryCodec.DeserializeInto((await store.Store.LoadAsync(hero.Id).ConfigureAwait(true))!, saved);
        saved.GetKillCount(134).Should().Be(2U);
        saved.HasDiscoveredItem(999).Should().BeTrue();
        saved.HasDiscoveredItem(201).Should().BeTrue();
    }

    private sealed class TroubledStore : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public TroubledStore(CharacterCodexRecord row)
        {
            _db.Codex.UpsertAsync(row).GetAwaiter().GetResult();
            _db.BeforeReadHook = () =>
            {
                this.Loads++;
                if (this.FailingLoads-- > 0)
                {
                    throw new IOException("the store is down");
                }
            };
            _db.BeforeWriteHook = (_, _) =>
            {
                this.Saves++;
                if (this.FailingSaves-- > 0)
                {
                    throw new IOException("the store is down");
                }
            };
        }

        public CodexStore Store => _db.Codex;

        public int FailingLoads { get; set; }

        public int FailingSaves { get; set; }

        public int Loads { get; private set; }

        public int Saves { get; private set; }

        public void Dispose() => _db.Dispose();
    }
}
