// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Progression.Achievements;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The first way down and the regions below are counted for achievements (ADR-227 D1, D6).</summary>
public sealed class UnderworldAchievementTests
{
    private const ulong Conn = 73UL;

    [Fact]
    public async Task ClimbingDownAShaft_CountsTheWayDown_AndTheRegionItArrivesIn()
    {
        WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new TestSinks()));
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        AchievementProbe achievements = new();
        directory.TryGetWorld("underworld", out AuthoritativeWorld? underworld).Should().BeTrue();
        underworld!.Shared.Achievements.Set(achievements.Ledger);
        (int x, int y) = FindShaft();
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Delver", 1, new CharacterLook(1, 0, []), (x + 0.5f) * 32f, (y + 1.25f) * 32f, 100f, 100f, 0, [],
            ManualClock.DefaultStart, WorldId: "caverns");
        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);

        OpStatus status = (await directory.SubmitPortalInteractAsync(Conn, "underworld", x, y).ConfigureAwait(true)).Status;

        status.Should().Be(OpStatus.Ok);
        (await achievements.CountAsync(hero.Id, AchievementCounter.Descents).ConfigureAwait(true)).Should().Be(1U);
        // The codex is read on another thread, and the region counts from then on.
        uint regions = 0U;
        await Eventually.UntilAsync(
            () => regions == 1U,
            "the region under the shaft is discovered",
            async () =>
            {
                underworld.StepFixedTick();
                regions = await achievements.CountAsync(hero.Id, AchievementCounter.DeepRegions).ConfigureAwait(false);
            }).ConfigureAwait(true);
    }

    [Theory]
    [InlineData("underworld", "caverns", 1.25f, OpStatus.Ok)]
    [InlineData("caverns", "underworld", 20f, OpStatus.OutOfRange)]
    public async Task AnAscent_AndARefusedPassage_CountNoWayDown(string from, string to, float tilesBelow, OpStatus expected)
    {
        WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new TestSinks()));
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        AchievementProbe achievements = new();
        directory.TryGetWorld(to, out AuthoritativeWorld? destination).Should().BeTrue();
        destination!.Shared.Achievements.Set(achievements.Ledger);
        (int x, int y) = FindShaft();
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Delver", 1, new CharacterLook(1, 0, []), (x + 0.5f) * 32f, (y + tilesBelow) * 32f, 100f, 100f, 0, [],
            ManualClock.DefaultStart, WorldId: from);
        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);

        OpStatus status = (await directory.SubmitPortalInteractAsync(Conn, to, x, y).ConfigureAwait(true)).Status;

        status.Should().Be(expected);
        (await achievements.CountAsync(hero.Id, AchievementCounter.Descents).ConfigureAwait(true)).Should().Be(0U);
    }

    // A character made before achievements is filled in once from its codex.
    [Theory]
    [InlineData(new[] { BiomeKind.GlowcapForest }, 1U, 1U)]
    [InlineData(new[] { BiomeKind.GlowcapForest, BiomeKind.SunlessShore, BiomeKind.CrystalForest, BiomeKind.SeaOfFire }, 4U, 1U)]
    [InlineData(new BiomeKind[0], 0U, 0U)]
    [InlineData(new[] { BiomeKind.Cavern }, 0U, 0U)]
    public async Task StoredHistory_CountsTheRegionsTheCodexHolds(BiomeKind[] discovered, uint regions, uint descents)
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        PlayerCodexState codex = new();
        ArgumentNullException.ThrowIfNull(discovered);
        foreach (BiomeKind biome in discovered)
        {
            _ = codex.TryDiscoverBiome(biome);
        }

        Guid character = Guid.NewGuid();
        await stores.Codex.UpsertAsync(CodexBinaryCodec.Serialize(character, codex)).ConfigureAwait(true);

        uint[] counts = await new StoredAchievementHistory(stores.Codex, tower: null, monsters: null).ReadAsync(character).ConfigureAwait(true);

        counts[(int)AchievementCounter.DeepRegions].Should().Be(regions);
        counts[(int)AchievementCounter.Descents].Should().Be(descents);
    }

    private static (int X, int Y) FindShaft()
    {
        CavernWorldGenerator mines = new(new ProceduralWorldGenerator(1337UL));
        for (int cy = -5; cy <= 5; cy++)
        {
            for (int cx = -5; cx <= 5; cx++)
            {
                if (mines.TryGetDeepShaft(cx, cy, out (int TileX, int TileY) tile))
                {
                    return tile;
                }
            }
        }

        throw new InvalidOperationException("No mine near the origin.");
    }
}
