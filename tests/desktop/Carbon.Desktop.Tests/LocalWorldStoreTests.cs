// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Abstractions.Singleplayer;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Local singleplayer world metadata persistence tests (ADR-064).</summary>
public sealed class LocalWorldStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"carbon-worlds-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void CreateAndList_OrdersMostRecentlyPlayedFirstAndDeduplicatesSlugs()
    {
        MutableClock clock = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        FileLocalWorldStore store = new(_root, clock);

        LocalWorldEntry first = store.Create("My Realm", 101UL);
        clock.Advance(TimeSpan.FromMinutes(10));
        LocalWorldEntry duplicate = store.Create("My Realm", 202UL);

        first.Id.Should().Be("my-realm");
        duplicate.Id.Should().Be("my-realm-2");
        File.Exists(Path.Combine(first.WorldDirectory, "world.ini")).Should().BeTrue();
        first.DatabasePath.Should().Be(Path.Combine(first.WorldDirectory, "world.db"));

        IReadOnlyList<LocalWorldEntry> listed = store.List();
        listed.Should().HaveCount(2);
        listed[0].Id.Should().Be("my-realm-2", "most recently played/created appears first");
        listed[1].Id.Should().Be("my-realm");

        clock.Advance(TimeSpan.FromMinutes(15));
        _ = store.TouchLastPlayed(first.Id);
        store.List()[0].Id.Should().Be("my-realm", "touching last-played promotes the world to top");

        LocalWorldEntry renamed = store.Rename(first.Id, "Renamed Realm");
        renamed.Name.Should().Be("Renamed Realm");
        renamed.Seed.Should().Be(101UL);
        store.List()[0].Name.Should().Be("Renamed Realm");
    }

    [Fact]
    public void Delete_RemovesTargetDirectoryAndRejectsPathTraversal()
    {
        FileLocalWorldStore store = new(_root);
        LocalWorldEntry entry = store.Create("Disposable", 99UL);
        Directory.Exists(entry.WorldDirectory).Should().BeTrue();

        store.Delete("../outside").Should().BeFalse();
        store.Delete("missing-world").Should().BeFalse();
        store.Delete(entry.Id).Should().BeTrue();

        Directory.Exists(entry.WorldDirectory).Should().BeFalse();
        store.List().Should().BeEmpty();
    }

    [Fact]
    public void Create_TransliteratesVietnameseDiacriticsIntoReadableSlug()
    {
        FileLocalWorldStore store = new(_root);

        LocalWorldEntry newWorld = store.Create("Thế Giới Mới", 42UL);
        LocalWorldEntry island = store.Create("Đảo Rồng", 7UL);

        newWorld.Id.Should().Be("the-gioi-moi");
        newWorld.Name.Should().Be("Thế Giới Mới");
        island.Id.Should().Be("dao-rong");
    }

    [Fact]
    public void WorldSeed_Resolve_HandlesBlankNumericTextUnicodeAndLongSeeds()
    {
        WorldSeed.Resolve("123456789").Should().Be(123456789UL);
        WorldSeed.Resolve(null).Should().BeGreaterThan(0UL);
        WorldSeed.Resolve("   ").Should().BeGreaterThan(0UL);

        ulong a = WorldSeed.Resolve("Đảo Rồng 2026");
        ulong b = WorldSeed.Resolve("  Đảo Rồng 2026 ");
        a.Should().Be(b);
        a.Should().NotBe(0UL);

        string longSeed = new('z', 400);
        WorldSeed.Resolve(longSeed).Should().Be(WorldSeed.Resolve(longSeed));
    }

    private sealed class MutableClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
