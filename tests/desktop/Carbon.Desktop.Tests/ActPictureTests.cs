// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The picture of the acts (ADR-135, prompt 223): a clip per act, one contact, and what starts there.</summary>
public sealed class ActPictureTests
{
    private static readonly PlayerAct[] s_acts =
    [
        PlayerAct.Drink, PlayerAct.Reach, PlayerAct.Hammer, PlayerAct.Fell, PlayerAct.Till, PlayerAct.Sow, PlayerAct.Pour,
        PlayerAct.Pluck, PlayerAct.Dig, PlayerAct.Kneel,
    ];

    [Fact]
    public void EveryAct_HasAClipInEveryViewWhoseContactMarkIsTheContactInCode()
    {
        string root = VectorArtValidator.TryFindArtRootDirectory()!;
        using JsonDocument body = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "characters/base_hero.cvg.json")));
        using JsonDocument other = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "characters/human_female.cvg.json")));
        other.RootElement.GetProperty("animationsFrom").GetString().Should().EndWith("base_hero.cvg.json", "the second body plays the same clips");
        JsonElement clips = body.RootElement.GetProperty("animations");

        foreach (PlayerAct act in s_acts)
        {
            ActionAnimationKind kind = ActAnimations.KindOf(act);
            foreach (Direction8 facing in (Direction8[])[Direction8.East, Direction8.West, Direction8.North, Direction8.South])
            {
                foreach (bool variant in (bool[])[false, true])
                {
                    string name = ActClips.Of(kind, facing, bothHands: variant, quick: variant)!;
                    clips.TryGetProperty(name, out JsonElement clip).Should().BeTrue($"{act} needs the clip {name}");
                    float mark = clip.GetProperty("phaseMarks").GetProperty("windupEnd").GetSingle();
                    float expected = name.StartsWith("hammer_quick", StringComparison.Ordinal) ? 0.30f : ActPicture.ContactFraction(kind);
                    mark.Should().BeApproximately(expected, 0.02f, $"the contact of {name} is where the art strikes");
                }
            }
        }
    }

    [Fact]
    public void Contact_IsReachedOncePerAct()
    {
        ActContactClock clock = new();
        int reached = 0;
        for (float elapsed = 0f; elapsed < 0.6f; elapsed += 1f / 60f)
        {
            ActionState action = new(ActionAnimationKind.Till, 0.55f, 0.55f - elapsed, Vector2.UnitX, 0U, 0);
            if (clock.Reaches(7UL, in action))
            {
                reached++;
                action.Progress.Should().BeGreaterThanOrEqualTo(ActPicture.ContactFraction(ActionAnimationKind.Till));
            }
        }

        reached.Should().Be(1);
    }

    [Fact]
    public void Dig_IsDrawnForTheThreeSecondsItLasts_AndEndsOnWalkingAway()
    {
        LocalActionState state = new() { Action = Dig() };
        int frames = 0;
        for (; state.Action.IsActive; frames++)
        {
            state.TickAction(1f / 60f, walking: false);
        }

        (frames / 60f).Should().BeApproximately(2.8f, 0.1f);

        state.Action = Dig();
        state.TickAction(1f / 60f, walking: true);
        state.Action.IsActive.Should().BeFalse();

        static ActionState Dig() => new(ActionAnimationKind.Dig, 0.70f, 0.70f, Vector2.UnitX, 0U, 0);
    }

    [Theory]
    [InlineData(PlayerAct.Reach, true)]
    [InlineData(PlayerAct.Sow, true)]
    [InlineData(PlayerAct.Pluck, true)]
    [InlineData(PlayerAct.Hammer, false)]
    [InlineData(PlayerAct.Till, false)]
    [InlineData(PlayerAct.Dig, false)]
    [InlineData(PlayerAct.Kneel, false)]
    public void WalkingAway_KeepsOnlyTheActsOfTheArms(PlayerAct act, bool stays)
    {
        ActionAnimationKind kind = ActAnimations.KindOf(act);
        ActPicture.IsShown(kind, moving: true, carried: false).Should().Be(stays);
        ActPicture.IsShown(kind, moving: false, carried: false).Should().BeTrue();
        ActPicture.IsShown(kind, moving: false, carried: true).Should().Be(act == PlayerAct.Reach, "a boat, a mount and water show little");
    }

    [Fact]
    public void Cells_StayWithinTheirNumberAndComeToAnEnd()
    {
        ActCells cells = new();
        ColorRgba colour = new(120, 90, 60, 255);
        foreach (PlayerAct act in s_acts)
        {
            ActCells one = new();
            one.Burst(act, Vector2.Zero, Vector2.UnitX, colour, colour);
            one.Count.Should().BeLessThanOrEqualTo(ActCells.MostPerAct, $"{act}");
        }

        cells.Burst(PlayerAct.Till, Vector2.Zero, Vector2.UnitX, colour, colour);
        cells.Count.Should().BeGreaterThan(0);
        for (int i = 0; i < 120; i++)
        {
            cells.Update(1f / 60f);
        }

        cells.Count.Should().Be(0);
    }

    [Fact]
    public void TwelvePlayersAtWork_AllocateNothingPerFrame()
    {
        ActCells cells = new();
        ActContactClock clock = new();
        ColorRgba colour = new(120, 90, 60, 255);
        Frame(cells, clock, colour, 0);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 1; frame < 600; frame++)
        {
            Frame(cells, clock, colour, frame);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }

    private static void Frame(ActCells cells, ActContactClock clock, ColorRgba colour, int frame)
    {
        for (int player = 0; player < 12; player++)
        {
            PlayerAct act = s_acts[player % s_acts.Length];
            ActionState action = new(ActAnimations.KindOf(act), 0.6f, 0.6f - (frame % 40 / 60f), Vector2.UnitX, 0U, 0);
            if (clock.Reaches((ulong)player, in action))
            {
                cells.Burst(act, Vector2.Zero, Vector2.UnitX, colour, colour);
            }
        }

        cells.Update(1f / 60f);
    }
}
