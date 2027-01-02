// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Maps.Caverns;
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
