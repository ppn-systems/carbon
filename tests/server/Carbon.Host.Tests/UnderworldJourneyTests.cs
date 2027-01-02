// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Items.Containers;
using Carbon.Maps.Caverns;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Down a shaft in one mine and up an ascent in another, and what happens to the place one comes back to (ADR-227 D4).</summary>
public sealed class UnderworldJourneyTests
{
    [Fact]
    public async Task DownInOneMine_UpInAnother_ReturnsToTheMouthOfTheSecond()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (CaveEntranceSite first, CaveEntranceSite second) = Mines(worlds);
        await DownAsync(worlds, first).ConfigureAwait(true);
        Vector2 firstMouth = Surface(first);
        CharacterRecord below = Record(worlds);
        below.ReturnWorldId.Should().Be("overworld");
        new Vector2(below.ReturnPositionX, below.ReturnPositionY).Should().Be(firstMouth, "the way down keeps the way home");

        await UpAsync(worlds, second).ConfigureAwait(true);

        worlds.World.WorldId.Should().Be("caverns");
        CharacterRecord up = Record(worlds);
        up.ReturnWorldId.Should().Be("overworld");
        new Vector2(up.ReturnPositionX, up.ReturnPositionY).Should().Be(Surface(second), "one's place is the mouth one comes up under");
        (int ladderX, int ladderY) = second.UndergroundSpawnTile;
        worlds.StandOn(ladderX, ladderY);
        await worlds.InteractAsync("overworld", second.TileX, second.TileY).ConfigureAwait(true);
        Vector2.Distance(worlds.Position, Surface(second)).Should().BeLessThan(3f * 32f);
    }

    [Fact]
    public async Task RisingAtTheSanctuaryAfterADeathBelow_LeavesTheLandBelow()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (CaveEntranceSite first, _) = Mines(worlds);
        await DownAsync(worlds, first).ConfigureAwait(true);
        AuthoritativeWorld under = worlds.World;
        PlayerState hero = worlds.Hero;
        under.Simulation.Entities.SetHealth(hero.Entity, new(0f, hero.Stats.MaxHealth));
        hero.IsDead = true;

        ValueTask<Carbon.Abstractions.World.WorldMutationOutcome> rising =
            worlds.Directory.SurvivalRequests.SubmitRespawnAsync(JourneyWorlds.Conn, RespawnMode.Sanctuary);
        worlds.Directory.StepFixedTick();
        (await rising.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        worlds.World.Should().NotBeSameAs(under);
        worlds.World.IsUnderground.Should().BeFalse();
        Vector2.Distance(worlds.Position, worlds.Directory.DefaultSpawnWorldPosition).Should().BeLessThan(3f * 32f);
        Record(worlds).ReturnWorldId.Should().Be("overworld");
    }

    [Fact]
    public async Task ALoginOfOneSavedDeadBelow_IsAtTheSanctuary_WithNoPlaceToGoBackTo()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (CaveEntranceSite first, _) = Mines(worlds);
        await DownAsync(worlds, first).ConfigureAwait(true);
        worlds.World.Simulation.Entities.SetHealth(worlds.Hero.Entity, new(0f, worlds.Hero.Stats.MaxHealth));
        worlds.Hero.IsDead = true;
        CharacterRecord below = Leave(worlds);
        below.WorldId.Should().Be("underworld");

        worlds.Directory.TryEnterWorld(JourneyWorlds.Conn, below).Status.Should().Be(OpStatus.Ok);

        worlds.World.IsUnderground.Should().BeFalse();
        Record(worlds).HasReturnPosition.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public async Task ALoginBelow_BesideALandingOrAwayFromIt_IsWhereOneLeft(int tilesAway)
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (CaveEntranceSite first, _) = Mines(worlds);
        await DownAsync(worlds, first).ConfigureAwait(true);
        if (tilesAway > 0)
        {
            (int x, int y) = JourneyWorlds.OpenGround(worlds.World, (int)(worlds.Position.X / 32f) + tilesAway, (int)(worlds.Position.Y / 32f));
            worlds.StandOn(x, y);
        }

        Vector2 stood = worlds.Position;
        CharacterRecord left = Leave(worlds);

        worlds.Directory.TryEnterWorld(JourneyWorlds.Conn, left).Status.Should().Be(OpStatus.Ok);

        worlds.World.WorldId.Should().Be("underworld");
        worlds.Position.Should().Be(stood);
        Record(worlds).ReturnWorldId.Should().Be("overworld");
    }

    [Fact]
    public async Task AConnectionLostWhileAScrollIsReadBelow_LeavesThemBelow_WithTheirPlaceKept()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        Guid characterId = Guid.Empty;
        JourneyWorlds worlds = await JourneyWorlds.StartAsync(
            (hero, _) =>
            {
                characterId = hero.Id;
                AccountRecord account = new(hero.AccountId, "walker", "WALKER", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false);
                db.Accounts.TryCreateAsync(account).GetAwaiter().GetResult().Should().BeTrue();
                db.Characters.TryCreateAsync(hero).GetAwaiter().GetResult().Should().BeTrue();
                return hero;
            },
            dependencies => dependencies with { CharacterStore = db.Characters }).ConfigureAwait(true);
        (CaveEntranceSite first, _) = Mines(worlds);
        await DownAsync(worlds, first).ConfigureAwait(true);
        worlds.Hero.Inventory.SetSlot(0, new ItemSlot(JourneyWorlds.RecallScroll, 1));
        worlds.World.TrySelectHotbarSlot(JourneyWorlds.Conn, 0).Should().Be(OpStatus.Ok);
        worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, Vector2.Zero, 0);
        worlds.Directory.StepFixedTick();
        worlds.Hero.Journey.Should().NotBeNull("the scroll is being read");
        Vector2 stood = worlds.Position;

        worlds.Directory.LeaveWorld(JourneyWorlds.Conn).Should().BeTrue();
        for (int tick = 0; tick < JourneySteps.LongestTicks; tick++)
        {
            worlds.Directory.StepFixedTick();
        }

        await worlds.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord saved = (await db.Characters.FindByIdAsync(characterId).ConfigureAwait(true))!;
        saved.WorldId.Should().Be("underworld");
        new Vector2(saved.PositionX, saved.PositionY).Should().Be(stood);
        saved.ReturnWorldId.Should().Be("overworld");
        new Vector2(saved.ReturnPositionX, saved.ReturnPositionY).Should().Be(Surface(first));
    }

    [Fact]
    public async Task SteppingAwayWhileTheMoveWaitsForItsTurn_KeepsThemWhereTheyAre()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (CaveEntranceSite first, _) = Mines(worlds);
        await ToTheShaftAsync(worlds, first).ConfigureAwait(true);
        AuthoritativeWorld mine = worlds.World;
        (int x, int y) = ShaftOf(worlds, first);
        WorldTransferOutcome outcome = default;
        Thread asking = new(() => outcome = worlds.Directory
            .SubmitPortalInteractAsync(JourneyWorlds.Conn, "underworld", x, y).AsTask().GetAwaiter().GetResult());

        lock (worlds.Directory.SessionGate)
        {
            asking.Start();
            SpinWait.SpinUntil(() => (asking.ThreadState & ThreadState.WaitSleepJoin) != 0, TimeSpan.FromSeconds(10)).Should().BeTrue();
            worlds.StandOn(x, y + 20);
        }

        asking.Join(TimeSpan.FromSeconds(10)).Should().BeTrue();
        outcome.Status.Should().Be(OpStatus.OutOfRange);
        worlds.World.Should().BeSameAs(mine);
    }

    // Two mines of different cells that the shipped seed has, each with its shaft.
    private static (CaveEntranceSite First, CaveEntranceSite Second) Mines(JourneyWorlds worlds)
    {
        AuthoritativeWorld overworld = worlds.World;
        CaveEntranceSite first = default;
        for (int cy = -4; cy <= 4; cy++)
        {
            for (int cx = -4; cx <= 4; cx++)
            {
                CaveEntranceSite site = overworld.CaveResolver!.GetCell(cx, cy);
                if (!site.Exists)
                {
                    continue;
                }

                if (first.Exists)
                {
                    return (first, site);
                }

                first = site;
            }
        }

        throw new InvalidOperationException("Fewer than two mines near the origin.");
    }

    private static Vector2 Surface(CaveEntranceSite site)
    {
        (float x, float y) = site.GetSurfaceReturnPosition(32f);
        return new Vector2(x, y);
    }

    private static (int X, int Y) ShaftOf(JourneyWorlds worlds, CaveEntranceSite site)
    {
        worlds.World.TryGetDeepLanding(in site, out Vector2 landing).Should().BeTrue();
        return ((int)MathF.Floor(landing.X / 32f), (int)MathF.Floor(landing.Y / 32f) - 1);
    }

    private static async Task ToTheShaftAsync(JourneyWorlds worlds, CaveEntranceSite site)
    {
        worlds.StandAt(Surface(site));
        await worlds.InteractAsync("caverns", site.TileX, site.TileY).ConfigureAwait(true);
        (int x, int y) = ShaftOf(worlds, site);
        worlds.StandOn(x, y + 1);
    }

    private static async Task DownAsync(JourneyWorlds worlds, CaveEntranceSite site)
    {
        await ToTheShaftAsync(worlds, site).ConfigureAwait(true);
        (int x, int y) = ShaftOf(worlds, site);
        await worlds.InteractAsync("underworld", x, y).ConfigureAwait(true);
    }

    private static async Task UpAsync(JourneyWorlds worlds, CaveEntranceSite site)
    {
        (int x, int y) = ShaftOf(worlds, site);
        worlds.StandOn(x, y + 1);
        await worlds.InteractAsync("caverns", x, y).ConfigureAwait(true);
    }

    // The record as it is now, without leaving for good.
    private static CharacterRecord Record(JourneyWorlds worlds)
    {
        AuthoritativeWorld world = worlds.World;
        CharacterRecord record = Leave(worlds);
        world.TryEnterWorld(JourneyWorlds.Conn, record).Status.Should().Be(OpStatus.Ok);
        return record;
    }

    private static CharacterRecord Leave(JourneyWorlds worlds)
    {
        worlds.World.TrySnapshotAndLeaveForTransfer(JourneyWorlds.Conn, out CharacterRecord? record, out _, out _).Should().BeTrue();
        return record!;
    }
}
