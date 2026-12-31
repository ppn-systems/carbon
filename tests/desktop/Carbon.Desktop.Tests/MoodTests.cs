// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a monster is read to feel (prompt 340, D6). Its patrol is 60, so above 78 it runs.</summary>
public sealed class MoodTests
{
    private const float Frame = 1f / 60f;
    private const float Pace = 60f;

    private enum Show
    {
        Notice,
        GiveUp,
        Weary,
    }

    // A stretch of a story: how long, how fast along x, and what is seen. The player stands to the east unless told.
    private sealed record Beat(float Seconds, float Speed, float Player = 200f, float Health = 1f, bool Striking = false, bool Boss = false);

    [Theory]
    [InlineData("calm", "")]
    [InlineData("noticed", "Notice")]
    [InlineData("noticed by a strike", "Notice")]
    [InlineData("too far to notice", "")]
    [InlineData("kiting archer", "Notice")]
    [InlineData("fleeing with little health", "Notice Weary")]
    [InlineData("walking home", "Notice GiveUp")]
    [InlineData("entering the view in mid-chase", "")]
    [InlineData("the march of a base defence", "")]
    [InlineData("weary boss", "")]
    public void Each_story_shows_its_moods(string story, string shown)
    {
        Mood mood = default;
        HashSet<Show> seen = [];
        float time = 0f;
        foreach (Beat beat in Story(story))
        {
            for (float end = time + beat.Seconds; time < end; time += Frame)
            {
                Feeling feeling = Step(ref mood, beat, time);
                if (feeling.Notice >= 0f)
                {
                    seen.Add(Show.Notice);
                }

                if (feeling.GiveUp >= 0f)
                {
                    seen.Add(Show.GiveUp);
                }

                if (feeling.Weary > 0f)
                {
                    seen.Add(Show.Weary);
                }
            }
        }

        string.Join(' ', seen).Should().Be(shown, story);
    }

    [Fact]
    public void AGivenUpHead_StaysLowUntilItStands()
    {
        Mood mood = default;
        float time = 0f;
        Feeling last = Run(ref mood, ref time, new Beat(1f, 0f), new Beat(1.5f, 100f), new Beat(4f, -36f));

        last.Low.Should().Be(1f);
        Run(ref mood, ref time, new Beat(1f, 0f)).Low.Should().Be(0f);
    }

    [Fact]
    public void Weariness_IsGoneWithAStrikeAndBackASecondAfter()
    {
        Mood mood = default;
        float time = 0f;
        Run(ref mood, ref time, new Beat(1f, 0f, Health: 0.2f)).Weary.Should().Be(1f);
        Run(ref mood, ref time, new Beat(0.1f, 0f, Health: 0.2f, Striking: true)).Weary.Should().Be(0f);
        Run(ref mood, ref time, new Beat(0.9f, 0f, Health: 0.2f)).Weary.Should().Be(0f);
        Run(ref mood, ref time, new Beat(0.5f, 0f, Health: 0.2f)).Weary.Should().Be(1f);
    }

    [Fact]
    public void AWearyOne_BreathesHalfAsFastAgain()
    {
        Mood mood = default;
        float time = 0f;
        float from = Run(ref mood, ref time, new Beat(1f, 0f, Health: 0.2f)).Breathed;

        (Run(ref mood, ref time, new Beat(2f, 0f, Health: 0.2f)).Breathed - from).Should().BeApproximately(1f, 0.05f);
    }

    [Fact]
    public void NoticeAndGiveUp_LeaveTheLegsToTheRun()
    {
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        foreach (ushort archetype in new ushort[] { 103, 102, 132, 110, 128, 112, 101 })
        {
            CompiledBuild build = MoodStage.Rig(archetype).Build!;
            foreach (CompiledVectorAnimation gesture in new[] { build.Gestures.Notice, build.Gestures.GiveUp })
            {
                for (float t = 0f; t <= 1f; t += 0.05f)
                {
                    gesture.Sample(t, isNormalized: true, bones);
                    if (build.Kind is BuildKind.Person or BuildKind.Giant or BuildKind.Beast)
                    {
                        bones[(int)VectorBoneId.LegLeft].Should().Be(BonePose.Identity);
                        bones[(int)VectorBoneId.LegRight].Should().Be(BonePose.Identity);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(false, false, true, true)]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, true, true)]
    public void Settings_KeepTheStance(bool reduceMotion, bool low, bool notices, bool weary)
    {
        FigureAnimator motion = new();
        CompiledVectorRig wolf = MoodStage.Rig(103);
        bool noticed = false;
        bool stooped = false;
        for (float time = 0f; time < 4f; time += Frame)
        {
            Vector2 velocity = time > 1f ? new Vector2(100f, 0f) : Vector2.Zero;
            FigureFrame frame = motion.Pose(new FigureMoment(1UL, wolf, velocity == Vector2.Zero ? "idle" : "walk", time, false, velocity, time)
            {
                Facing = Vector2.UnitX,
                Gait = new Gait(32f, Pace),
                Feel = new ImpactFeelOptions(ReduceMotion: reduceMotion),
                Low = low,
                Seen = new Sighting(new Vector2(200f, 0f), 0.2f, false, false),
            });
            noticed |= frame.Layers.Mood.IsActive;
            stooped |= frame.Layers.Bearing.IsActive;
        }

        (noticed, stooped).Should().Be((notices, weary));
    }

    private static Beat[] Story(string name) => name switch
    {
        "calm" => [new Beat(3f, 0f), new Beat(2f, 36f)],
        "noticed" => [new Beat(1f, 0f), new Beat(2f, 100f)],
        "noticed by a strike" => [new Beat(1f, 0f), new Beat(1f, 0f, Striking: true)],
        "too far to notice" => [new Beat(1f, 0f), new Beat(2f, 100f, Player: 500f)],
        "kiting archer" => [new Beat(1f, 0f), new Beat(0.5f, 0f, Striking: true), new Beat(1f, -100f),
            new Beat(0.5f, 0f, Striking: true), new Beat(1f, -100f)],
        "fleeing with little health" => [new Beat(1f, 0f), new Beat(1.5f, 100f), new Beat(3f, -100f, Health: 0.2f)],
        "walking home" => [new Beat(1f, 0f), new Beat(1.5f, 100f), new Beat(3.5f, -36f)],
        "entering the view in mid-chase" => [new Beat(3f, 100f)],
        "the march of a base defence" => [new Beat(6f, 100f, Player: -200f)],
        "weary boss" => [new Beat(2f, 0f, Health: 0.1f, Boss: true)],
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "no such story"),
    };

    private static Feeling Run(ref Mood mood, ref float time, params Beat[] beats)
    {
        Feeling last = Feeling.None;
        foreach (Beat beat in beats)
        {
            for (float end = time + beat.Seconds; time < end; time += Frame)
            {
                last = Step(ref mood, beat, time);
            }
        }

        return last;
    }

    private static Feeling Step(ref Mood mood, Beat beat, float time)
    {
        Sighting seen = new(new Vector2(beat.Player, 0f), beat.Health, beat.Boss, beat.Striking);
        return mood.Step(in seen, new Vector2(beat.Speed, 0f), Pace, time);
    }
}
