// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Maps.Hydrology;
using Carbon.ScreenshotTool.Drivers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class CaptureSubjectTests
{
    private static readonly WaterView s_dry = new(SwimState.Walking, WaterDepthTier.Dry, 0f, 0f, 0f);

    [Fact]
    public void IsCaptureWaiting_MonsterOffScreen_WaitsThenReportsMissing()
    {
        CaptureSubject subject = new("monster");
        List<RemoteEntityView> world = [Monster(new Vector2(5000f, 0f))];

        subject.IsCaptureWaiting(View(30, world, s_dry)).Should().BeTrue("the only monster is off screen");
        subject.IsCaptureWaiting(View(900, world, s_dry)).Should().BeFalse("the wait runs out");
        subject.Failure.Should().Contain("monster", "the scenario saves no picture and names what is missing");
    }

    [Fact]
    public void IsCaptureWaiting_MonsterMidScreen_StopsWaiting()
    {
        CaptureSubject subject = new("monster");
        List<RemoteEntityView> world = [Monster(new Vector2(640f, 360f))];

        subject.IsCaptureWaiting(View(30, world, s_dry)).Should().BeFalse("the monster is framed");
        subject.Failure.Should().BeNull();
    }

    [Fact]
    public void IsCaptureWaiting_PlayerDied_StopsWaitingEvenWithAMonsterMidScreen()
    {
        CaptureSubject subject = new("monster");

        subject.IsCaptureWaiting(View(30, [Monster(new Vector2(5000f, 0f))], s_dry, playerDead: true)).Should().BeFalse("a death ends the wait");
        subject.Failure.Should().Contain("died");
    }

    [Fact]
    public void IsCaptureWaiting_BossSubject_IgnoresOtherMonsters()
    {
        CaptureSubject subject = new("boss");
        RemoteEntityView monster = Monster(new Vector2(640f, 360f));

        subject.IsCaptureWaiting(View(30, [monster], s_dry)).Should().BeTrue("an eel is not the boss");
        subject.IsCaptureWaiting(View(31, [monster, monster with { Rank = MonsterRank.Boss }], s_dry)).Should().BeFalse();
        subject.Failure.Should().BeNull();
    }

    [Fact]
    public void IsCaptureWaiting_SwimSubjectOnLand_Waits()
    {
        CaptureSubject subject = new("swim");

        subject.IsCaptureWaiting(View(30, [], s_dry)).Should().BeTrue();
        subject.IsCaptureWaiting(View(31, [], s_dry with { SwimState = SwimState.Swimming })).Should().BeFalse();
    }

    [Fact]
    public void IsCaptureWaiting_Companion_WaitsForAnotherPlayerOnScreen()
    {
        CaptureSubject subject = new("companion");
        RemoteEntityView elsewhere = Monster(new Vector2(5000f, 0f)) with { Kind = EntityKind.Player };

        subject.IsCaptureWaiting(View(30, [Monster(new Vector2(640f, 360f)), elsewhere], s_dry))
            .Should().BeTrue("a monster is no companion, and the other player is off screen");
        subject.IsCaptureWaiting(View(31, [elsewhere with { Position = new Vector2(10f, 10f) }], s_dry))
            .Should().BeFalse("the companion is on screen");
    }

    [Fact]
    public void Steer_FarMonster_WalksTowardItAndStopsWhenClose()
    {
        CaptureSubject subject = new("monster");

        subject.Steer(Vector2.Zero, [Monster(new Vector2(1000f, 0f))], Vector2.Zero).Should().Be(Vector2.UnitX);
        subject.Steer(Vector2.UnitY, [Monster(new Vector2(100f, 0f))], Vector2.Zero).Should().Be(Vector2.Zero);
    }

    [Fact]
    public void Steer_NoSubject_KeepsMove() =>
        new CaptureSubject(string.Empty).Steer(Vector2.UnitY, [Monster(new Vector2(1000f, 0f))], Vector2.Zero).Should().Be(Vector2.UnitY);

    private static RemoteEntityView Monster(Vector2 position) => new(1UL, EntityKind.Monster, "slime", position, Vector2.Zero, 10f, 10f, 10f);

    [Theory]
    [InlineData("monster:129", 129)]
    [InlineData("monster:130,131", 131)]
    public void IsCaptureWaiting_SpeciesSubject_WaitsForOneOfItsSpecies(string asked, int species)
    {
        CaptureSubject subject = new(asked);
        RemoteEntityView other = Monster(new Vector2(640f, 360f)) with { ArchetypeId = 1 };

        subject.IsCaptureWaiting(View(30, [other], s_dry)).Should().BeTrue("another species is not the subject");
        subject.IsCaptureWaiting(View(31, [other, other with { ArchetypeId = (ushort)species }], s_dry)).Should().BeFalse();
        subject.Failure.Should().BeNull();
    }

    [Fact]
    public void IsCaptureWaiting_SpeciesSubject_IsMorePatientThanAnyMonster()
    {
        CaptureSubject any = new("monster");
        CaptureSubject species = new("monster:129");

        any.IsCaptureWaiting(View(900, [], s_dry)).Should().BeFalse();
        species.IsCaptureWaiting(View(2999, [], s_dry)).Should().BeTrue();
        species.IsCaptureWaiting(View(3000, [], s_dry)).Should().BeFalse();
        species.Failure.Should().Contain("monster:129 after 3000 frames");
    }

    [Fact]
    public void Steer_SpeciesSubject_WalksTowardTheNearestOfItsSpecies()
    {
        CaptureSubject subject = new("monster:129,130");
        RemoteEntityView near = Monster(new Vector2(0f, 200f)) with { ArchetypeId = 1 };
        RemoteEntityView wanted = Monster(new Vector2(900f, 0f)) with { ArchetypeId = 130 };
        RemoteEntityView farther = Monster(new Vector2(-2000f, 0f)) with { ArchetypeId = 129 };

        subject.Steer(Vector2.Zero, [near, farther, wanted], Vector2.Zero).Should().Be(Vector2.UnitX);
    }

    [Theory]
    [InlineData("monster:")]
    [InlineData("monster:yeti")]
    public void IsCaptureWaiting_SpeciesThatIsNoNumber_Fails(string asked)
    {
        CaptureSubject subject = new(asked);

        subject.IsCaptureWaiting(View(900, [], s_dry)).Should().BeFalse();
        subject.Failure.Should().Contain("unknown subject");
    }

    private static CaptureFrame View(int frame, IReadOnlyList<RemoteEntityView> world, WaterView water, bool playerDead = false, bool playerFallen = false) =>
        new(frame, world, water, static p => p, new Vector2(1280f, 720f), playerDead, playerFallen);
}
