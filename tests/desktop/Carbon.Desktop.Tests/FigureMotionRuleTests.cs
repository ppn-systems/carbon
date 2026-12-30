// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Graphics.Animation.Directions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Turning, weight, waiting and the settings of how a figure moves (prompt 340, ADR-179).</summary>
public sealed class FigureMotionRuleTests
{
    private const float Frame = 1f / 60f;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);

    private static CompiledVectorRig Wolf
    {
        get
        {
            _ = s_art.TryGetMonster(103, out CompiledVectorRig? rig);
            return rig!;
        }
    }

    [Theory]
    [InlineData(0.2f, Direction8.South)]
    [InlineData(-0.2f, Direction8.North)]
    public void Turning_round_passes_through_the_front_once(float y, Direction8 between)
    {
        FigureAnimator motion = new();
        _ = motion.Face(1UL, new Vector2(1f, 0f), false, false, 0f);
        int pictures = 0;
        Direction8 last = Direction8.East;
        for (int frame = 1; frame <= 20; frame++)
        {
            Direction8 shown = motion.Face(1UL, new Vector2(-1f, y), false, false, frame * Frame);
            pictures += shown == between && last != between ? 1 : 0;
            last = shown;
        }

        pictures.Should().Be(1);
        last.Should().BeOneOf(Direction8.West, Direction8.SouthWest, Direction8.NorthWest);
    }

    [Fact]
    public void An_attack_faces_its_aim_in_the_first_frame()
    {
        FigureAnimator motion = new();
        _ = motion.Face(1UL, new Vector2(1f, 0f), false, false, 0f);

        motion.Face(1UL, new Vector2(-1f, 0f), atOnce: true, false, Frame).Should().Be(Direction8.West);
    }

    [Theory]
    [InlineData(ActionAnimationKind.Fell, Direction8.West)]
    [InlineData(ActionAnimationKind.Till, Direction8.West)]
    [InlineData(ActionAnimationKind.Kneel, Direction8.West)]
    [InlineData(ActionAnimationKind.None, Direction8.South)]
    public void AnotherPlayerAtWork_FacesItInTheFirstFrame(ActionAnimationKind act, Direction8 shown)
    {
        FigureAnimator motion = new();
        RunningAction running = new();
        RemoteEntityView player = new(5UL, EntityKind.Player, "other", Vector2.Zero, Vector2.Zero, 8f, 100f, 100f, FacingDirection: new Vector2(1f, 0f));
        _ = motion.Face(in player, false, 0f);
        if (act != ActionAnimationKind.None)
        {
            running.Start(act);
        }

        // The picture of another player carries the time left of the act as its attack animation.
        RemoteEntityView turned = player with { FacingDirection = new Vector2(-1f, 0f), ActiveActionKind = running.Kind, AttackAnimRemaining = running.RemainingSeconds };

        // With nothing in hand the turn takes its picture from the front.
        motion.Face(in turned, false, Frame).Should().Be(shown);
    }

    [Fact]
    public void ActsBegin_ASecondApartInAGroupOfTen_AndTwoGroupsCanMeet()
    {
        ReadOnlySpan<CompiledVectorAnimation> acts = Wolf.Build!.Acts;
        Dictionary<(ulong Id, long Period), float> begun = new();
        for (ulong id = 100UL; id <= 110UL; id++)
        {
            bool acting = false;
            for (int step = 0; step < 150_000; step++)
            {
                float clock = step * 0.02f;
                bool now = Waiting.At(id, clock, 0f, acts).Act >= 0;
                if (now && !acting)
                {
                    begun[(id, (long)MathF.Floor((clock - (id % 10)) / 10f))] = clock;
                }

                acting = now;
            }
        }

        int met = 0;
        foreach (((ulong id, long period), float start) in begun)
        {
            for (ulong other = id + 1UL; other <= 109UL; other++)
            {
                if (begun.TryGetValue((other, period), out float theirs))
                {
                    MathF.Abs(theirs - start).Should().BeGreaterThanOrEqualTo(0.97f, $"{id} and {other} in period {period}");
                }
            }

            // 110 is of the next group: its jitter is its own.
            met += id == 109UL && begun.TryGetValue((110UL, period + 1), out float next) && MathF.Abs(next - start) < 0.5f ? 1 : 0;
        }

        begun.Count.Should().BeGreaterThan(3000);
        met.Should().BePositive();
    }

    [Fact]
    public void A_heading_on_an_edge_does_not_flicker()
    {
        FigureAnimator motion = new();
        float edge = MathF.PI / 8f;
        Direction8 first = motion.Face(1UL, Heading(edge - 0.02f), false, false, 0f);
        for (int frame = 1; frame <= 30; frame++)
        {
            float angle = edge + (frame % 2 == 0 ? 0.05f : -0.05f);
            motion.Face(1UL, Heading(angle), false, false, frame * Frame).Should().Be(first);
        }

        motion.Face(1UL, Heading(edge + 0.2f), false, false, 1f).Should().NotBe(first, "past the slack it turns");
    }

    [Fact]
    public void Two_of_a_pack_do_not_breathe_together()
    {
        float a = Waiting.Breath(21UL, 0f) - Waiting.Breath(22UL, 0f);
        float b = Waiting.Breath(21UL, 20f) - Waiting.Breath(22UL, 20f);

        MathF.Abs(a - b).Should().BeGreaterThan(0.2f, "their breaths drift apart, not only start apart");
        (Waiting.Breath(21UL, 10f) - Waiting.Breath(21UL, 0f)).Should().BeInRange(8.8f, 11.2f);
    }

    [Fact]
    public void NeighboursOfAPack_DoNotBeginAnActInTheSameSecond()
    {
        ReadOnlySpan<CompiledVectorAnimation> acts = Wolf.Build!.Acts;
        float[] begun = new float[6];
        for (int id = 0; id < begun.Length; id++)
        {
            begun[id] = FirstAct((ulong)(100 + id), 4f, acts);
        }

        for (int i = 0; i < begun.Length; i++)
        {
            for (int j = i + 1; j < begun.Length; j++)
            {
                MathF.Abs(begun[i] - begun[j]).Should().BeGreaterThanOrEqualTo(0.9f, $"{i} and {j}");
            }
        }
    }

    [Fact]
    public void AStandingFigure_ActsAfterAWaitAndRestsBetween()
    {
        ReadOnlySpan<CompiledVectorAnimation> acts = Wolf.Build!.Acts;
        float first = FirstAct(5UL, 4f, acts);

        first.Should().BeGreaterThanOrEqualTo(4f);
        float next = FirstAct(5UL, first + 3f, acts);
        (next - first).Should().BeInRange(6f, 14f);
    }

    [Fact]
    public void A_step_ends_a_small_act()
    {
        FigureAnimator motion = new();
        CompiledVectorRig rig = Wolf;
        float time = 0f;
        RigPoseLayers layers = default;
        while (layers.Act.Clip is null && time < 40f)
        {
            time += Frame;
            layers = motion.Bear(Standing(rig, time));
        }

        layers.Act.Clip.Should().NotBeNull();
        layers = motion.Bear(Standing(rig, time + Frame) with { Velocity = new Vector2(100f, 0f), Idle = false });
        layers.Act.Weight.Should().BeGreaterThan(0.5f, "it fades, not cuts");

        layers = motion.Bear(Standing(rig, time + 0.12f) with { Velocity = new Vector2(100f, 0f), Idle = false });
        layers.Act.Clip.Should().BeNull("gone within a tenth of a second");
    }

    [Fact]
    public void ASetOffBody_SinksAndLeansIntoTheWay_AndLeansBackWhenItStops()
    {
        FigureAnimator motion = new();
        CompiledVectorRig hero = s_art.DefaultCharacterRig!;
        _ = motion.Bear(Standing(hero, 0f));

        _ = motion.Bear(Standing(hero, 0.06f) with { Velocity = new Vector2(180f, 0f), Idle = false });
        RigPoseLayers start = motion.Bear(Standing(hero, 0.12f) with { Velocity = new Vector2(180f, 0f), Idle = false });

        start.SinkPixels.Should().BeGreaterThan(0.9f);
        start.LeanRadians.Should().BeGreaterThan(0.07f, "eastward, into the way");

        _ = motion.Bear(Standing(hero, 1f));
        RigPoseLayers stop = motion.Bear(Standing(hero, 1.09f));
        stop.LeanRadians.Should().BeLessThan(-0.05f, "back against the way");
    }

    [Fact]
    public void The_hero_and_another_player_move_alike()
    {
        FigureAnimator motion = new();
        CompiledVectorRig hero = s_art.DefaultCharacterRig!;

        // Ids that breathe and step from the same phase.
        for (int frame = 0; frame < 90; frame++)
        {
            float time = frame * Frame;
            Vector2 velocity = frame < 40 ? new Vector2(180f, 0f) : (frame < 60 ? new Vector2(-300f, 20f) : Vector2.Zero);
            Direction8 one = motion.Face(1UL, velocity, false, false, time);
            Direction8 two = motion.Face(8UL, velocity, false, false, time);
            LocomotionSample first = motion.Walk(1UL, hero, velocity, time);
            LocomotionSample second = motion.Walk(8UL, hero, velocity, time);
            RigPoseLayers a = motion.Bear(Standing(hero, time) with { Key = 1UL, Velocity = velocity, Idle = false, Hero = true });
            RigPoseLayers b = motion.Bear(Standing(hero, time) with { Key = 8UL, Velocity = velocity, Idle = false, Hero = true });

            one.Should().Be(two);
            first.Should().Be(second);
            (a.SinkPixels, a.LeanRadians, a.Act).Should().Be((b.SinkPixels, b.LeanRadians, b.Act));
        }
    }

    [Fact]
    public void ReduceMotion_LeavesOutTheWeightTheActsAndThePictureBetween()
    {
        FigureAnimator motion = new();
        CompiledVectorRig rig = Wolf;
        _ = motion.Face(1UL, new Vector2(1f, 0f), false, true, 0f);
        motion.Face(1UL, new Vector2(-1f, 0f), false, true, Frame).Should().Be(Direction8.West);

        _ = motion.Bear(Standing(rig, 0f) with { ReduceMotion = true });
        for (float time = Frame; time < 30f; time += 0.05f)
        {
            RigPoseLayers layers = motion.Bear(Standing(rig, time) with { ReduceMotion = true });
            layers.Act.Clip.Should().BeNull();
            layers.SinkPixels.Should().Be(0f);
        }

        motion.Bear(Standing(rig, 30.1f) with { ReduceMotion = true, Velocity = new Vector2(100f, 0f) }).LeanRadians.Should().Be(0f);
    }

    [Fact]
    public void Low_LeavesOutTheActsAndKeepsTheWeight()
    {
        FigureAnimator motion = new();
        CompiledVectorRig rig = Wolf;
        _ = motion.Bear(Standing(rig, 0f) with { Low = true });
        for (float time = Frame; time < 30f; time += 0.05f)
        {
            motion.Bear(Standing(rig, time) with { Low = true }).Act.Clip.Should().BeNull();
        }

        _ = motion.Bear(Standing(rig, 31f) with { Low = true, Idle = false, Velocity = new Vector2(100f, 0f) });
        motion.Bear(Standing(rig, 31.06f) with { Low = true, Idle = false, Velocity = new Vector2(100f, 0f) })
            .SinkPixels.Should().BeGreaterThan(0.5f);
    }

    [Fact]
    public void Sixty_moving_figures_allocate_nothing()
    {
        FigureAnimator motion = new();
        CompiledVectorRig rig = Wolf;
        float time = 0f;
        void Frames(int round)
        {
            time += Frame;
            for (ulong id = 1; id <= 60; id++)
            {
                Vector2 velocity = round / 40 % 2 == 0 ? new Vector2(id % 2 == 0 ? 100f : -170f, 10f) : Vector2.Zero;
                _ = motion.Face(id, velocity, false, false, time);
                _ = motion.Pose(new FigureMoment(id, rig, velocity == Vector2.Zero ? "idle" : "walk", time, false, velocity, time)
                {
                    Facing = velocity,
                    Gait = new Gait(32f, 60f),
                    Feel = ImpactFeelOptions.Default,
                    OnFoot = true,
                    MayWait = true,
                    Shoves = true,
                    HurtAmplitude = 1f,
                    HitFlash = (round + (int)id) % 90 == 0 ? 0.16f : 0f,
                    Seen = new Sighting(new Vector2(200f, 0f), id % 3 == 0 ? 0.2f : 1f, false, (round + (int)id) % 200 < 20),
                });
            }

            motion.Prune(time);
        }

        AllocationProbe.Measure(600, 200, Frames).Bytes.Should().Be(0);
    }

    private static Vector2 Heading(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    private static Stance Standing(CompiledVectorRig rig, float time) =>
        new(9UL, rig, Vector2.Zero, time) { OnFoot = true, Idle = true };

    private static float FirstAct(ulong id, float earliest, ReadOnlySpan<CompiledVectorAnimation> acts)
    {
        for (float clock = earliest; clock < earliest + 30f; clock += 0.02f)
        {
            if (Waiting.At(id, clock, earliest, acts).Act >= 0)
            {
                return clock;
            }
        }

        return float.NaN;
    }
}
