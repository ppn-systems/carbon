// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A miner's cache holds one to three stacks and fills again once nobody is by (ADR-194 D5).</summary>
public sealed class MinerCacheRefillTests
{
    private const ulong Conn = 194UL;

    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;

    [Fact]
    public void ACacheNewlyLaid_HoldsOneToThreeStacks()
    {
        Fixture f = new();

        f.Lay(tilesAway: 40);

        f.Chest!.IsEmpty.Should().BeFalse();
        Enumerable.Range(0, ChestState.SlotCount).Count(i => f.Chest.GetSlot(i).Quantity > 0).Should().BeInRange(1, 3);
    }

    [Fact]
    public void AnEmptiedCache_WaitsForTheRefillTime()
    {
        Fixture f = new();
        f.Lay(tilesAway: 40);
        f.Empty();
        f.Time.Advance(TimeSpan.FromHours(2) - TimeSpan.FromSeconds(1));

        f.World.MinerCaches.StepLocked();

        f.Chest!.IsEmpty.Should().BeTrue();

        f.Time.Advance(TimeSpan.FromSeconds(1));
        f.World.MinerCaches.StepLocked();

        f.Chest!.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public void AnEmptiedCache_DoesNotFill_WhileSomeoneIsWithinThirtyTiles()
    {
        Fixture f = new();
        f.Lay(tilesAway: 29);
        f.Empty();
        f.Time.Advance(TimeSpan.FromHours(3));

        f.World.MinerCaches.StepLocked();

        f.Chest!.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void ACacheSeenAgain_IsNotRefilledOutOfTurn()
    {
        Fixture f = new();
        f.Lay(tilesAway: 40);
        f.Empty();

        f.World.MinerCaches.OnCacheLocked(f.CacheX, f.CacheY, isNew: false);
        f.World.MinerCaches.StepLocked();

        f.Chest!.IsEmpty.Should().BeTrue();
    }

    private sealed class Fixture
    {
        public Fixture()
        {
            static string Read(string file) => File.ReadAllText(Path.Combine(s_configDir, file));
            GameEconomy economy = GameEconomy.Load(ShippedDocuments.With(("treasure.json", Read("treasure.json"))));
            this.World = TestWorld.Create(new RecordingOutboundSink(), d => d with
            {
                Economy = economy,
                Creatures = TestCreatures.WithoutWanderers(),
                Entropy = TestGameplayEntropy.Create(194UL),
                Time = this.Time,
            });

            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), "Delver", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
                DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
            this.World.StepFixedTick();
        }

        public AuthoritativeWorld World { get; }

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));

        public int CacheX { get; private set; }

        public int CacheY { get; private set; }

        public ChestState? Chest =>
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(this.CacheX), Chunk2D.ToChunkCoord(this.CacheY), out ChunkDelta? delta) &&
            delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(this.CacheX), Chunk2D.ToLocalCoord(this.CacheY), out ChestState? chest)
                ? chest
                : null;

        public void Lay(int tilesAway)
        {
            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            this.CacheX = (int)MathF.Floor(spawn.X / 32f) + tilesAway;
            this.CacheY = (int)MathF.Floor(spawn.Y / 32f);
            this.World.Chunks.Buildings.ForcePlaceStructure(this.CacheX, this.CacheY, StructureKind.MinerCache);
            this.World.MinerCaches.OnCacheLocked(this.CacheX, this.CacheY, isNew: true);
            this.Chest.Should().NotBeNull();
        }

        /// <summary>Takes everything out, as a looter leaves it.</summary>
        public void Empty()
        {
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(this.CacheX), Chunk2D.ToChunkCoord(this.CacheY), out ChunkDelta? delta).Should().BeTrue();
            delta!.Contents.SetChest(
                Chunk2D.ToLocalCoord(this.CacheX),
                Chunk2D.ToLocalCoord(this.CacheY),
                new ChestState { FilledAtUnixMs = this.Chest!.FilledAtUnixMs });
        }
    }
}
