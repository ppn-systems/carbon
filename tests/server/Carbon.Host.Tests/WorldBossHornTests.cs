// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.Notices;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The horn that calls a world boss in a singleplayer world, through a real world (ADR-201).</summary>
public sealed class WorldBossHornTests
{
    private const long Turn = 1000L * WorldBossFixture.Period;

    [Fact]
    public void Horn_IsSpentWhenTheBossAppears_AMinuteAfterTheAnnouncement()
    {
        WorldBossFixture f = Alone();
        Blow(f);

        Horns(f).Should().Be(3, "the horn is kept while the spot is looked for");
        Told(f, SystemNoticeKind.WorldBossHornSounded);
        f.World.BossFight.Phase.Should().Be(WorldBossPhase.None);

        Announce(f);

        Horns(f).Should().Be(3, "nothing is paid before the boss is there");
        f.LastStatus().Phase.Should().Be(WorldBossPhase.Announced);
        f.LastStatus().TimeLeftMs.Should().BeInRange(55_000U, 60_000U);
        Told(f, SystemNoticeKind.WorldBossAnnounced);

        Pass(f, 61);
        f.World.BossFight.Phase.Should().Be(WorldBossPhase.Active);
        Horns(f).Should().Be(2);
    }

    [Fact]
    public void Restart_InTheAnnouncedMinute_KeepsTheHorn()
    {
        WorldBossFixture f = Alone();
        Blow(f);
        Announce(f);

        f.World.LeaveWorld(1UL).Should().BeTrue();
        f.Enter(1UL);

        Horns(f).Should().Be(3, "what is saved in that minute still holds the horn");
    }

    [Theory]
    [InlineData("waited", null)]
    [InlineData("dropped", SystemNoticeKind.WorldBossHornGone)]
    [InlineData("left", SystemNoticeKind.WorldBossHornGone)]
    [InlineData("locked", SystemNoticeKind.WorldBossHornBagBusy)]
    public void AnnouncedBoss_ThatIsNotPaidFor_DoesNotCome(string meanwhile, SystemNoticeKind? notice)
    {
        WorldBossFixture f = Alone();
        Blow(f);
        Announce(f);
        if (meanwhile == "dropped")
        {
            f.Player(1UL).Inventory.SetSlot(0, default);
        }
        else if (meanwhile == "left")
        {
            f.World.LeaveWorld(1UL);
        }
        else if (meanwhile == "locked")
        {
            PaymentPicture.Lock(f.World, f.Player(1UL));
        }

        // A pause stops the ticks and not the clock, so the whole fight can be over when they go on.
        Pass(f, meanwhile == "waited" ? 3_600 : 61);
        Pass(f, 1);

        f.World.BossFight.Phase.Should().Be(WorldBossPhase.None);
        f.World.BossFight.Entity.IsValid.Should().BeFalse();
        if (meanwhile != "left")
        {
            f.LastStatus().Phase.Should().Be(WorldBossPhase.None, "the announced card goes");
        }

        if (meanwhile is "waited" or "locked")
        {
            Horns(f).Should().Be(3);
        }

        if (notice is { } said)
        {
            Told(f, said);
        }
    }

    [Fact]
    public void CalledBoss_Falls_PaysTheShareAndCompletesTheQuest()
    {
        WorldBossFixture f = Alone();
        f.Player(1UL).Quest = QuestWorldFixture.QuestAt("together_boss");

        Call(f);
        Kill(f);

        f.World.BossFight.Phase.Should().Be(WorldBossPhase.Defeated);
        f.Player(1UL).Wallet.Gold.Should().BePositive();
        f.Player(1UL).Quest.Progress.Should().Be(1L);
    }

    [Fact]
    public void TwoCalledOneAfterTheOther_EachPayTheirOwnShare()
    {
        WorldBossFixture f = Alone();
        Call(f);
        long first = f.World.BossFight.Turn;
        Kill(f);
        long paid = f.Player(1UL).Wallet.Gold;
        SitOutTheResult(f);

        Call(f);
        f.World.BossFight.Turn.Should().BeGreaterThan(first);
        Kill(f);

        f.Player(1UL).Wallet.Gold.Should().BeGreaterThan(paid);
        Horns(f).Should().Be(1);
    }

    [Fact]
    public void ScheduledTurn_StillComesAfterACalledBoss()
    {
        WorldBossFixture f = Alone();
        Call(f);
        Kill(f);
        SitOutTheResult(f);

        f.At(-600);

        f.World.BossFight.Phase.Should().Be(WorldBossPhase.Announced);
        f.World.BossFight.Turn.Should().Be(Turn);
    }

    [Fact]
    public void ScheduledTurn_HeldUpByACalledBoss_ComesLateAndIsNotLost()
    {
        WorldBossFixture f = Alone(secondsAhead: 660);
        Call(f);
        f.At(100);
        f.World.BossFight.Turn.Should().BeLessThan(Turn, "the called boss is still the one there");
        Kill(f);
        long called = f.World.BossFight.Turn;
        SitOutTheResult(f);
        f.Settle();

        f.World.BossFight.Phase.Should().Be(WorldBossPhase.Announced);
        f.World.BossFight.Turn.Should().BeGreaterThan(called).And.BeGreaterThan(Turn);
    }

    [Theory]
    [InlineData("village", SystemNoticeKind.WorldBossHornNotHere)]
    [InlineData("dungeon", SystemNoticeKind.WorldBossHornNotHere)]
    [InlineData("there", SystemNoticeKind.WorldBossHornBusy)]
    [InlineData("soon", SystemNoticeKind.WorldBossHornSoon)]
    [InlineData("ground", SystemNoticeKind.WorldBossHornNoGround)]
    public void Refusal_KeepsTheHornAndSaysWhy(string refusal, SystemNoticeKind notice)
    {
        WorldBossFixture f = Alone(
            secondsAhead: refusal == "soon" ? 300 : 3000,
            kind: refusal == "dungeon" ? WorldKind.Dungeon : WorldKind.Overworld,
            tune: refusal == "ground" ? "ground" : null);
        if (refusal == "village")
        {
            f.Move(1UL, Village(f));
        }
        else if (refusal == "there")
        {
            Call(f);
            Pass(f, 3);
        }
        else if (refusal == "ground")
        {
            f.World.Chunks.Buildings.PlaceStructure(0, 0, TestStructures.Blueprint(StructureKind.WoodFloor));
        }

        int held = Horns(f);
        f.Notices.ClearReceivedCalls();
        Blow(f);
        Announce(f);

        Horns(f).Should().Be(held);
        Told(f, notice);
    }

    [Fact]
    public void Server_DoesNothingWithTheHorn()
    {
        WorldBossFixture f = Alone(singleplayer: false);

        Blow(f);
        Pass(f, 30);

        Horns(f).Should().Be(3);
        f.World.CallSearching.Should().BeFalse();
        f.World.BossFight.Phase.Should().Be(WorldBossPhase.None);
        f.Notices.DidNotReceiveWithAnyArgs().Notify(default, default, default!);
    }

    [Theory]
    [InlineData(true, 1, 1.4f)]
    [InlineData(false, 1, 3f)]
    [InlineData(true, 2, 1.4f * 1.6f)]
    public void Health_IsSmallerForOneHeroAlone(bool singleplayer, int fighters, float factor)
    {
        WorldBossFixture f = new(players: fighters, singleplayer: singleplayer);
        f.Raise();
        for (ulong connection = 1; connection <= (ulong)fighters; connection++)
        {
            f.World.LandBlowOnWorldBoss(connection, 1f);
        }

        f.Step(1);

        f.BossMaxHealth.Should().BeApproximately(f.World.BossFight.LairHealth * factor, 1f);
    }

    /// <summary>One player out in the open with three horns in hand, well ahead of turn 1000.</summary>
    private static WorldBossFixture Alone(
        int secondsAhead = 3000, WorldKind kind = WorldKind.Overworld, bool singleplayer = true, string? tune = null)
    {
        WorldBossFixture f = new(
            tune: tune is null ? null : j => j["structureClearanceTiles"] = 100_000,
            kind: kind,
            now: DateTimeOffset.UnixEpoch.AddSeconds(Turn - secondsAhead),
            singleplayer: singleplayer);
        f.Player(1UL).Inventory.SetSlot(0, new ItemSlot(f.Economy.ItemRules.ItemCatalog.ResolveId("titan_horn"), 3));
        f.Move(1UL, OpenGround(f));
        f.Player(1UL).IsGodMode = true;
        return f;
    }

    private static Vector2 OpenGround(WorldBossFixture f)
    {
        for (int tiles = 100; ; tiles += 50)
        {
            Vector2 at = f.World.DefaultSpawnWorldPosition + new Vector2(tiles * 32f, 0f);
            if (f.World.Chunks.Generator.Landmarks?.IsNearAny((int)(at.X / 32f), (int)(at.Y / 32f), 64) != true)
            {
                return at;
            }
        }
    }

    private static void Blow(WorldBossFixture f)
    {
        f.Player(1UL).HasPendingAttack = true;
        f.Step(1);
    }

    private static void Announce(WorldBossFixture f)
    {
        for (int i = 0; f.World.CallSearching; i++)
        {
            i.Should().BeLessThan(30_000, "the search ends");
            f.Step(1);
        }

        f.Step();
    }

    /// <summary>Blows the horn and waits until the boss it calls stands in the world.</summary>
    private static void Call(WorldBossFixture f)
    {
        Blow(f);
        Announce(f);
        Pass(f, 61);
        f.World.BossFight.Phase.Should().Be(WorldBossPhase.Active);
    }

    private static void Kill(WorldBossFixture f)
    {
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Step();
    }

    /// <summary>The result of a fight stays up for half a minute; no horn and no turn comes meanwhile.</summary>
    private static void SitOutTheResult(WorldBossFixture f)
    {
        f.Step(31 * WorldBossFixture.TickRate);
        f.World.BossFight.Phase.Should().Be(WorldBossPhase.None);
    }

    private static Vector2 Village(WorldBossFixture f)
    {
        for (int tileX = 0; ; tileX += 16)
        {
            for (int tileY = -2000; tileY <= 2000; tileY += 16)
            {
                if (f.World.Chunks.Generator.Landmarks?.IsNearAny(tileX, tileY, 0) == true)
                {
                    return new Vector2(tileX * 32f, tileY * 32f);
                }
            }
        }
    }

    private static void Pass(WorldBossFixture f, int seconds)
    {
        f.Clock.Now = f.Clock.Now.AddSeconds(seconds);
        f.Step();
    }

    private static int Horns(WorldBossFixture f) => f.Player(1UL).Inventory.GetSlot(0).Quantity;

    private static void Told(WorldBossFixture f, SystemNoticeKind kind) =>
        f.Notices.Received().Notify(1UL, kind, Arg.Any<string[]>());
}
