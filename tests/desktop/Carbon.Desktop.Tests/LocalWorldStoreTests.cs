// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Common.Seasons;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Economy.Rules;
using Carbon.Testing;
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
        ManualClock clock = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        FileLocalWorldStore store = new(_root, clock);

        LocalWorldEntry first = store.Create("My Realm", 101UL);
        clock.Advance(TimeSpan.FromMinutes(10));
        LocalWorldEntry duplicate = store.Create("My Realm", 202UL);

        first.Id.Should().Be("my-realm");
        duplicate.Id.Should().Be("my-realm-2");
        File.Exists(Path.Combine(first.WorldDirectory, "world.ini")).Should().BeTrue();
        first.DatabaseDirectory.Should().Be(Path.Combine(first.WorldDirectory, "db"));

        IReadOnlyList<LocalWorldEntry> listed = store.List();
        listed.Should().HaveCount(2);
        listed[0].Id.Should().Be("my-realm-2", "most recently played/created appears first");
        listed[1].Id.Should().Be("my-realm");

        clock.Advance(TimeSpan.FromMinutes(15));
        _ = store.TouchLastPlayed(first.Id);
        store.List()[0].Id.Should().Be("my-realm", "touching last-played promotes the world to top");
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

    [Theory]
    [InlineData("Thế Giới Mới", "the-gioi-moi")]
    [InlineData("Đảo Rồng 2026!", "dao-rong-2026")]
    [InlineData("  ---  ", "world")]
    [InlineData("", "world")]
    [InlineData("CON", "world-con")]
    [InlineData("nul", "world-nul")]
    [InlineData("COM1", "world-com1")]
    [InlineData("lpt9", "world-lpt9")]
    [InlineData("Đây là một tên thế giới rất dài vượt quá ba mươi hai ký tự chuẩn", "day-la-mot-ten-the-gioi-rat-dai")]
    public void WorldSlug_Normalize_HandlesVietnamesePunctuationLengthAndFallback(string rawName, string expectedSlug)
    {
        string normalized = WorldSlug.Normalize(rawName);
        normalized.Should().Be(expectedSlug);
        normalized.Length.Should().BeLessThanOrEqualTo(32);
    }

    [Fact]
    public void CreateAndUpdate_PersistsAllowCheatsToggleWithFalseDefault()
    {
        FileLocalWorldStore store = new(_root);

        LocalWorldEntry defaultWorld = store.Create("Survival Safe", 123UL);
        defaultWorld.AllowCheats.Should().BeFalse();
        defaultWorld.CheatsUsed.Should().BeFalse();

        LocalWorldEntry cheatWorld = store.Create("Sandbox Realm", 456UL, allowCheats: true);
        cheatWorld.AllowCheats.Should().BeTrue();
        cheatWorld.CheatsUsed.Should().BeTrue();

        IReadOnlyList<LocalWorldEntry> reloaded = store.List();
        reloaded.Should().Contain(w => w.Id == defaultWorld.Id && !w.AllowCheats && !w.CheatsUsed);
        reloaded.Should().Contain(w => w.Id == cheatWorld.Id && w.AllowCheats && w.CheatsUsed);

        LocalWorldEntry toggledOn = store.Update(defaultWorld.Id, "Survival Cheats", allowCheats: true);
        toggledOn.AllowCheats.Should().BeTrue();
        toggledOn.CheatsUsed.Should().BeTrue();
        toggledOn.Name.Should().Be("Survival Cheats");

        LocalWorldEntry toggledOffAgain = store.Update(defaultWorld.Id, "Survival Cheats", allowCheats: false);
        toggledOffAgain.AllowCheats.Should().BeFalse();
        toggledOffAgain.CheatsUsed.Should().BeTrue("cheats_used remains sticky once activated");
        store.List().Should().Contain(w => w.Id == defaultWorld.Id && !w.AllowCheats && w.CheatsUsed);
    }

    [Fact]
    public void CreateAndUpdate_KeepTheRulesOfTheWorld()
    {
        FileLocalWorldStore store = new(_root);
        WorldRules harsh = new()
        {
            Difficulty = Difficulty.Harsh,
            PowerRate = 5,
            GrowthRate = 4,
            TrainingRate = 2,
            Festival = SeasonKind.Tet,
        };

        LocalWorldEntry made = store.Create("Ruled", 1UL, rules: harsh);
        store.List().Should().ContainSingle().Which.Rules.Should().Be(harsh);

        _ = store.Update(made.Id, "Renamed", allowCheats: false);
        store.List().Should().ContainSingle().Which.Rules.Should().Be(harsh, "a change that says nothing of the rules keeps them");

        _ = store.TouchLastPlayed(made.Id);
        store.List().Should().ContainSingle().Which.Rules.Should().Be(harsh);

        _ = store.Update(made.Id, "Renamed", allowCheats: false, rules: WorldRules.Standard);
        store.List().Should().ContainSingle().Which.Rules.Should().Be(WorldRules.Standard);
    }

    [Fact]
    public void List_AWorldWithARuleThatIsNotOffered_LeavesItOut()
    {
        FileLocalWorldStore store = new(_root);
        LocalWorldEntry made = store.Create("Ruled", 1UL, rules: new WorldRules { Difficulty = Difficulty.Harsh });
        string ini = Path.Combine(made.WorldDirectory, "world.ini");
        File.WriteAllText(ini, File.ReadAllText(ini).Replace("difficulty = harsh", "difficulty = nightmare", StringComparison.Ordinal));

        store.List().Should().BeEmpty();
    }
}
