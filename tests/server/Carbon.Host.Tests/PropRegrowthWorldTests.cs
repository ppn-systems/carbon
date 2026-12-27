// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Maps.Props;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

/// <summary>
/// ADR-040 through the authoritative world: mined stone and ore never come back, a regrowing plant comes back only where
/// no living player sees it, a pending regrowth survives a server restart, and nothing grows into a player standing on the tile. Tree stages are covered by
/// <see cref="TreeGrowthWorldTests"/>.
/// </summary>
public sealed class PropRegrowthWorldTests
{
    private const int BushSeconds = 5;

    // The fixture's unseenWithinTiles is 8: the hero sees a plant from two tiles away and not from twenty.
    private const int Near = 2;
    private const int Far = 20;
    private const int TickRate = RegrowthWorldFixture.TickRate;

    [Fact]
    public async Task TryHarvestProp_BoulderMined_NeverComesBack()
    {
        (int x, int y) = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.Boulder, outsideClearing: true);
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(
            RegrowthWorldFixture.Rules(), x, y, new ItemSlot(TestItemIds.CrystalPickaxe, 1, 0, 500f)).ConfigureAwait(true);

        f.StrikeUntilGone(x, y);
        f.Step(120 * TickRate);

        f.IsDestroyed(x, y).Should().BeTrue("stone and ore never come back (ADR-040 D2)");
    }

    [Fact]
    public async Task TryHarvestProp_BushCleared_ComesBackAfterRegrowDelay()
    {
        (int x, int y) = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.Bush, outsideClearing: true);
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(
            RegrowthWorldFixture.Rules(bushSeconds: BushSeconds), x, y, ItemSlot.Empty).ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        f.World.Players.TryGetByConnection(RegrowthWorldFixture.Conn, out PlayerState? forager).Should().BeTrue();

        f.StrikeUntilGone(x, y);
        f.IsDestroyed(x, y).Should().BeTrue();
        f.Stand(x, y, Far);
        f.Step((BushSeconds + 2) * TickRate);
        f.Stand(x, y, Near);

        f.IsDestroyed(x, y).Should().BeFalse("regrowing flora returns after its configured delay, out of sight");
        (await achievements.CountAsync(forager!.SourceCharacter.Id, AchievementCounter.Harvested).ConfigureAwait(true)).Should().Be(1U);
    }

    [Theory]
    [OnEachProvider]
    public async Task InitializeFromStoreAsync_ServerRestartsWhileFloraRegrows_ItStillComesBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        (int x, int y) = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.Bush, outsideClearing: true);
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(
            RegrowthWorldFixture.Rules(bushSeconds: 30), x, y, ItemSlot.Empty, database: database).ConfigureAwait(true);
        f.StrikeUntilGone(x, y);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        AuthoritativeWorld restarted = await f.RestartAsync().ConfigureAwait(true);
        RegrowthWorldFixture.IsDestroyed(restarted, RegrowthWorldFixture.Conn, x, y).Should().BeTrue("the bush is still gone after the restart");
        RegrowthWorldFixture.Stand(restarted, x, y, Far);
        for (int i = 0; i < 32 * TickRate; i++)
        {
            restarted.StepFixedTick();
        }

        RegrowthWorldFixture.Stand(restarted, x, y, Near);

        RegrowthWorldFixture.IsDestroyed(restarted, RegrowthWorldFixture.Conn, x, y).Should().BeFalse("the respawn timer was saved with the chunk and survived the restart");
    }

    [Theory]
    [OnEachProvider]
    public async Task InitializeFromStoreAsync_ServerRestartsWhileATreeIsAStump_ItStillGrowsBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        (int x, int y) = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.OakTree, outsideClearing: true);
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(RegrowthWorldFixture.Rules(), x, y, ItemSlot.Empty, database: database).ConfigureAwait(true);
        _ = f.StrikeUntil(x, y, p => p.Stage == TreeGrowthStage.Stump);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        AuthoritativeWorld restarted = await f.RestartAsync().ConfigureAwait(true);
        RegrowthWorldFixture.Probe(restarted, RegrowthWorldFixture.Conn, x, y).Should().Be((false, TreeGrowthStage.Stump), "the stage was saved with the chunk");
        for (int i = 0; i < 7 * TickRate; i++)
        {
            restarted.StepFixedTick();
        }

        RegrowthWorldFixture.Probe(restarted, RegrowthWorldFixture.Conn, x, y).Stage.Should().Be(TreeGrowthStage.Sapling, "the next-stage timer survived the restart");
    }

    [Fact]
    public async Task ProcessPropRespawns_PlayerStandsOnTheTile_FloraWaitsForThem()
    {
        (int x, int y) = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.Bush, outsideClearing: true);
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(
            RegrowthWorldFixture.Rules(bushSeconds: BushSeconds), x, y, ItemSlot.Empty, standOnTile: true).ConfigureAwait(true);

        f.StrikeUntilGone(x, y);
        f.Step((BushSeconds + 4) * TickRate);

        f.IsDestroyed(x, y).Should().BeTrue("nothing grows into a player standing on the tile");
    }

    [Fact]
    public async Task ProcessPropRespawns_PlayerSeesADueBush_ItWaitsAndComesBackOnceTheyHaveLeft()
    {
        (RegrowthWorldFixture f, int x, int y) = await ClearBushAsync().ConfigureAwait(true);
        using RegrowthWorldFixture _ = f;

        f.Step((BushSeconds + 4) * TickRate);
        f.IsDestroyed(x, y).Should().BeTrue("a plant does not appear before the eyes of a player");

        f.Stand(x, y, Far);
        f.Step((2 + 1) * TickRate); // blockedRetrySeconds, and the once-a-second step
        f.Stand(x, y, Near);

        f.IsDestroyed(x, y).Should().BeFalse("it comes back at the next try once nobody sees the tile");
    }

    [Fact]
    public async Task ProcessPropRespawns_PlayerNearADueBushIsDead_ItComesBack()
    {
        (RegrowthWorldFixture f, int x, int y) = await ClearBushAsync().ConfigureAwait(true);
        using RegrowthWorldFixture _ = f;
        f.World.Players.TryGetByConnection(RegrowthWorldFixture.Conn, out PlayerState? hero).Should().BeTrue();
        hero!.IsDead = true;

        f.Step((BushSeconds + 4) * TickRate);

        f.IsDestroyed(x, y).Should().BeFalse("a dead player holds nothing back");
    }

    private static async Task<(RegrowthWorldFixture Fixture, int X, int Y)> ClearBushAsync()
    {
        (int x, int y) = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.Bush, outsideClearing: true);
        RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(
            RegrowthWorldFixture.Rules(bushSeconds: BushSeconds), x, y, ItemSlot.Empty).ConfigureAwait(true);
        f.StrikeUntilGone(x, y);
        return (f, x, y);
    }
}
