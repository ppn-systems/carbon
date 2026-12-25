// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Networking.Replication;
using Carbon.Maps.Building;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A standing villager looks at whoever came near enough to talk, and south again once they left (prompt 186).</summary>
public sealed class VillagerGazeTests
{
    private const float Frame = 1f / 60f;
    private static readonly Vector2 s_home = new(500f, 500f);
    private static readonly Vector2 s_south = new(0f, 1f);
    private static readonly Vector2 s_west = new(-1f, 0f);
    private static readonly Vector2 s_near = s_home + new Vector2(-(StationReach.NpcPx - 1f), 0f);
    private static readonly Vector2 s_slack = s_home + new Vector2(-(StationReach.NpcPx + VillagerGaze.SlackPx - 1f), 0f);
    private static readonly Vector2 s_far = s_home + new Vector2(-(StationReach.NpcPx + VillagerGaze.SlackPx + 1f), 0f);

    [Fact]
    public void Advance_APlayerWithinTalkingReach_TurnsAfter80To200Milliseconds()
    {
        for (ulong id = 1; id <= 64; id++)
        {
            VillagerGaze gaze = new(id);

            Run(gaze, VillagerGaze.NoticeMinSeconds - Frame, s_near);
            gaze.Facing(s_south).Should().Be(s_south, $"villager {id} has not noticed yet");
            Run(gaze, VillagerGaze.NoticeMaxSeconds - VillagerGaze.NoticeMinSeconds + (3f * Frame), s_near);

            gaze.Facing(s_south).Should().Be(s_west, $"villager {id} looks at the player");
        }
    }

    [Fact]
    public void Advance_NeighbouringIds_NoticeAtDifferentMoments()
    {
        int early = 0;
        for (ulong id = 1; id <= 64; id++)
        {
            VillagerGaze gaze = new(id);
            Run(gaze, 0.14f, s_near);
            early += gaze.Facing(s_south) == s_west ? 1 : 0;
        }

        early.Should().BeInRange(16, 48);
    }

    [Fact]
    public void Advance_APlayerOutsideTalkingReach_IsNotLookedAt()
    {
        VillagerGaze gaze = new(7);

        Run(gaze, 1f, s_slack);

        gaze.Facing(s_south).Should().Be(s_south);
    }

    [Fact]
    public void Advance_WithinTheSlack_KeepsWatchingWithoutFlipping()
    {
        VillagerGaze gaze = new(7);
        Run(gaze, 0.5f, s_near);

        for (int i = 0; i < 200; i++)
        {
            Run(gaze, 0.05f, (i % 2) == 0 ? s_slack : s_near);
            gaze.Facing(s_south).Should().Be(s_west);
        }

        Run(gaze, 5f, s_slack);
        gaze.Facing(s_south).Should().Be(s_west);
    }

    [Fact]
    public void Advance_APlayerWhoLeft_IsForgottenAfterAWhile()
    {
        VillagerGaze gaze = new(7);
        Run(gaze, 0.5f, s_near);

        Run(gaze, VillagerGaze.ForgetSeconds - 0.1f, s_far);
        gaze.Facing(s_west).Should().Be(s_west);
        Run(gaze, 0.2f, s_far);

        gaze.Facing(s_west).Should().Be(s_south);
    }

    [Fact]
    public void Advance_AWalkingVillager_LooksWhereItGoes()
    {
        VillagerGaze gaze = new(7);
        Vector2 heading = new(1f, 0f);
        Run(gaze, 0.5f, s_near);

        for (int i = 0; i < 60; i++)
        {
            gaze.Advance(Frame, s_home, heading * 20f, s_near);
            gaze.Facing(heading).Should().Be(heading);
        }
    }

    private static void Run(VillagerGaze gaze, float seconds, Vector2 player)
    {
        for (float elapsed = 0f; elapsed < seconds - 0.0001f; elapsed += Frame)
        {
            gaze.Advance(Frame, s_home, Vector2.Zero, player);
        }
    }
}
