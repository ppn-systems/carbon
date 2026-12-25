// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Networking.Replication;
using Carbon.Maps.Building;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Whom a standing villager looks at: the player, a neighbour, or south (prompts 186 and 293).</summary>
public sealed class VillagerAttentionTests
{
    private const float Frame = 1f / 60f;
    private static readonly Vector2 s_home = new(500f, 500f);
    private static readonly Vector2 s_south = new(0f, 1f);
    private static readonly Vector2 s_east = new(1f, 0f);
    private static readonly Vector2 s_west = new(-1f, 0f);
    private static readonly Vector2 s_near = s_home + new Vector2(-(StationReach.NpcPx - 1f), 0f);
    private static readonly Vector2 s_slack = s_home + new Vector2(-(StationReach.NpcPx + VillagerAttention.SlackPx - 1f), 0f);
    private static readonly Vector2 s_far = s_home + new Vector2(-(StationReach.NpcPx + VillagerAttention.SlackPx + 1f), 0f);
    private static readonly Vector2 s_nowhere = new(-5000f, -5000f);

    [Fact]
    public void Advance_APlayerWithinTalkingReach_TurnsAfter80To200Milliseconds()
    {
        for (ulong id = 1; id <= 64; id++)
        {
            Stage stage = new();
            RemoteEntityState villager = stage.Add(id, s_home);

            stage.Run(VillagerRegard.NoticeMinSeconds - Frame, s_near);
            Facing(villager).Should().Be(s_south, $"villager {id} has not noticed yet");
            stage.Run(VillagerRegard.NoticeMaxSeconds - VillagerRegard.NoticeMinSeconds + (3f * Frame), s_near);

            Facing(villager).Should().Be(s_west, $"villager {id} looks at the player");
        }
    }

    [Fact]
    public void Advance_NeighbouringIds_NoticeAtDifferentMoments()
    {
        int early = 0;
        for (ulong id = 1; id <= 64; id++)
        {
            Stage stage = new();
            RemoteEntityState villager = stage.Add(id, s_home);
            stage.Run(0.14f, s_near);
            early += Facing(villager) == s_west ? 1 : 0;
        }

        early.Should().BeInRange(16, 48);
    }

    [Fact]
    public void Advance_APlayerOutsideTalkingReach_IsNotLookedAt()
    {
        Stage stage = new();
        RemoteEntityState villager = stage.Add(7, s_home);

        stage.Run(1f, s_slack);

        Facing(villager).Should().Be(s_south);
    }

    [Fact]
    public void Advance_WithinTheSlack_KeepsWatchingWithoutFlipping()
    {
        Stage stage = new();
        RemoteEntityState villager = stage.Add(7, s_home);
        stage.Run(0.5f, s_near);

        for (int i = 0; i < 200; i++)
        {
            stage.Run(0.05f, (i % 2) == 0 ? s_slack : s_near);
            Facing(villager).Should().Be(s_west);
        }

        stage.Run(5f, s_slack);
        Facing(villager).Should().Be(s_west);
    }

    [Fact]
    public void Advance_APlayerWhoLeft_IsForgottenAfterAWhile()
    {
        Stage stage = new();
        RemoteEntityState villager = stage.Add(7, s_home);
        stage.Run(2.5f, s_near);

        stage.Run(VillagerAttention.ForgetSeconds - 0.1f, s_far);
        Facing(villager).Should().Be(s_west);
        stage.Run(0.2f, s_far);

        Facing(villager).Should().Be(s_south);
    }

    [Fact]
    public void A_trader_that_steps_keeps_looking_at_the_hero_beside_it()
    {
        Stage stage = new();
        RemoteEntityState villager = stage.Add(7, s_home);
        stage.Run(0.5f, s_near);
        villager.Velocity = new Vector2(14f, 0f);
        villager.FacingDir = s_east;

        for (int i = 0; i < 6; i++)
        {
            stage.Run(Frame, s_near);
            Facing(villager).Should().Be(s_west);
        }
    }

    [Fact]
    public void A_smith_at_work_keeps_looking_at_the_hero_through_its_longer_walk()
    {
        Stage stage = new();
        RemoteEntityState smith = stage.Add(7, s_home);
        stage.Run(0.5f, s_near);
        smith.Velocity = new Vector2(14f, 0f);
        smith.FacingDir = s_east;

        stage.Run(0.8f, s_near);

        Facing(smith).Should().Be(s_west, "a walk of 0.74 s does not turn its back on the one it serves");
    }

    [Fact]
    public void Advance_AWalkingVillager_LooksWhereItGoes()
    {
        Stage stage = new();
        RemoteEntityState villager = stage.Add(7, s_home);
        stage.Run(0.5f, s_near);
        villager.Velocity = new Vector2(20f, 0f);
        villager.FacingDir = s_east;
        stage.Run(VillagerAttention.WatchingStepSeconds + Frame, s_near);

        for (int i = 0; i < 60; i++)
        {
            stage.Run(Frame, s_near);
            Facing(villager).Should().Be(s_east);
        }
    }

    [Fact]
    public void A_standing_villager_with_nothing_to_look_at_faces_south()
    {
        Stage stage = new();
        RemoteEntityState villager = stage.Add(7, s_home);
        villager.Velocity = new Vector2(20f, 0f);
        villager.FacingDir = s_east;
        stage.Run(1f, s_nowhere);
        villager.Velocity = Vector2.Zero;

        stage.Run(VillagerAttention.SettleSeconds - (2f * Frame), s_nowhere);
        Facing(villager).Should().Be(s_east, "it has only just stopped");
        stage.Run(3f * Frame, s_nowhere);

        Facing(villager).Should().Be(s_south);
    }

    [Fact]
    public void Two_standing_villagers_face_each_other_and_part_together()
    {
        Stage stage = new();
        RemoteEntityState left = stage.Add(7, s_home);
        RemoteEntityState right = stage.Add(8, s_home + new Vector2(64f, 0f));

        float met = stage.Until(() => Facing(left) == s_east, 8f);
        met.Should().BeGreaterThanOrEqualTo(VillagerAttention.SettleSeconds - Frame);
        Facing(right).Should().Be(s_west);

        float lasted = stage.Until(() => Facing(left) == s_south, 8f);
        lasted.Should().BeInRange(VillagerAttention.MeetingMinSeconds - (2f * Frame), VillagerAttention.MeetingMaxSeconds + (2f * Frame));
        Facing(right).Should().Be(s_south, "both end together");

        for (float t = 0f; t < VillagerAttention.MeetingRestSeconds - 0.5f; t += Frame)
        {
            stage.Run(Frame, s_nowhere);
            Facing(left).Should().Be(s_south);
            Facing(right).Should().Be(s_south);
        }

        stage.Until(() => Facing(left) == s_east, 8f);
        Facing(right).Should().Be(s_west);
    }

    [Fact]
    public void Advance_VillagersFartherApartThanNeighbours_DoNotMeet()
    {
        Stage stage = new();
        RemoteEntityState left = stage.Add(7, s_home);
        RemoteEntityState right = stage.Add(8, s_home + new Vector2(VillagerAttention.NeighbourPx + 1f, 0f));

        stage.Run(60f, s_nowhere);

        Facing(left).Should().Be(s_south);
        Facing(right).Should().Be(s_south);
    }

    [Fact]
    public void The_hero_is_looked_at_before_a_neighbour()
    {
        Stage stage = new();
        RemoteEntityState left = stage.Add(7, s_home);
        RemoteEntityState right = stage.Add(8, s_home + new Vector2(70f, 0f));
        stage.Until(() => Facing(left) == s_east, 8f);

        stage.Run(0.3f, s_near);

        Facing(left).Should().Be(s_west);
        Facing(right).Should().Be(s_south, "the look between them ended for both");
    }

    [Fact]
    public void Advance_APartnerThatStepsOnceKeepsTheLook_AndOneThatWalksOffEndsIt()
    {
        Stage stage = new();
        RemoteEntityState left = stage.Add(7, s_home);
        RemoteEntityState right = stage.Add(8, s_home + new Vector2(64f, 0f));
        stage.Until(() => Facing(left) == s_east, 8f);

        right.Velocity = new Vector2(14f, 0f);
        right.FacingDir = s_east;
        stage.Run(6f * Frame, s_nowhere);
        Facing(left).Should().Be(s_east);
        Facing(right).Should().Be(s_west);

        stage.Run(VillagerAttention.StepSeconds, s_nowhere);
        Facing(right).Should().Be(s_east, "it walks off");
        Facing(left).Should().Be(s_south);
    }

    [Fact]
    public void Advance_APartnerThatLeftTheWorld_IsNotStaredAfter()
    {
        Stage stage = new();
        RemoteEntityState left = stage.Add(7, s_home);
        _ = stage.Add(8, s_home + new Vector2(64f, 0f));
        stage.Until(() => Facing(left) == s_east, 8f);

        stage.World.Remove(8);
        stage.Run(Frame, s_nowhere);

        Facing(left).Should().Be(s_south);
    }

    [Fact]
    public void Villagers_at_rest_allocate_nothing()
    {
        Stage stage = new();
        for (ulong id = 1; id <= 60; id++)
        {
            _ = stage.Add(id, s_home + new Vector2(id % 10 * 40f, id / 10 * 40f));
        }

        AllocationResult window = AllocationProbe.Measure(3600, warmupIterations: 3600, _ => stage.Attention.Advance(Frame, stage.World, s_near));

        window.Bytes.Should().Be(0, window.ToString());
    }

    private static Vector2 Facing(RemoteEntityState villager) => villager.Regard!.Facing(villager.FacingDir);

    private sealed class Stage
    {
        public Dictionary<ulong, RemoteEntityState> World { get; } = [];

        public VillagerAttention Attention { get; } = new();

        public RemoteEntityState Add(ulong id, Vector2 at)
        {
            RemoteEntityState villager = new() { NetworkId = id, Position = at, Regard = new VillagerRegard(id) };
            this.World.Add(id, villager);
            return villager;
        }

        public void Run(float seconds, Vector2 player)
        {
            for (float elapsed = 0f; elapsed < seconds - 0.0001f; elapsed += Frame)
            {
                this.Attention.Advance(Frame, this.World, player);
            }
        }

        // Frames until the condition holds, in seconds; fails after the given time.
        public float Until(System.Func<bool> holds, float seconds)
        {
            float elapsed = 0f;
            while (!holds())
            {
                elapsed.Should().BeLessThan(seconds);
                this.Run(Frame, s_nowhere);
                elapsed += Frame;
            }

            return elapsed;
        }
    }
}
