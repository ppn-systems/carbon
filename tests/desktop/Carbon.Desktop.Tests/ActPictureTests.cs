// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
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
                    float expected = ActPicture.ContactFraction(kind, mends: name.StartsWith("hammer_quick", StringComparison.Ordinal));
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
    public void EveryActButASwing_HasAPictureThatLeadsBackToIt()
    {
        foreach (PlayerAct act in Enum.GetValues<PlayerAct>())
        {
            if (act is not (PlayerAct.None or PlayerAct.Swing))
            {
                ActAnimations.ActOf(ActAnimations.KindOf(act)).Should().Be(act);
            }
        }
    }

    [Fact]
    public void AHammer_IsHeardAsBuildingOnATileOnly()
    {
        WorldSoundCues.ActionCue(ActionAnimationKind.Hammer, ConsumedSound.Silent, onTile: true).Should().Be(AudioCueIds.BuildPlace);
        WorldSoundCues.ActionCue(ActionAnimationKind.Hammer, ConsumedSound.Silent, onTile: false).Should().BeNull();
    }

    [Theory]
    [InlineData(ActionAnimationKind.Till)]
    [InlineData(ActionAnimationKind.Dig)]
    public void WalkingAway_EndsTheAct_AndStoppingDoesNotBringItBack(ActionAnimationKind kind)
    {
        LocalActionState state = new(QuietFeatures.Instance);
        state.Begin(kind, Vector2.UnitX, 0U);
        ActContactClock clock = new();
        int bursts = 0;
        for (int frame = 0; frame < 240; frame++)
        {
            // Stands through the first contact, walks a moment, stands again.
            state.TickAction(1f / 60f, walking: frame is >= 30 and < 36);
            ActionState action = state.Action;
            bursts += clock.Reaches(1UL, in action) ? 1 : 0;
            if (frame >= 30)
            {
                action.IsActive.Should().BeFalse();
            }
        }

        bursts.Should().Be(1);
    }

    [Fact]
    public void WalkingStillSeenAsAnActStarts_IsNotWalkingAwayFromIt()
    {
        ActRun run = ActRun.Of(ActionAnimationKind.Till);

        run.Advance(ActionAnimationKind.Till, 0.55f, 0.55f, 0.02f, walking: true).Should().BeGreaterThan(0f);
        run.Advance(ActionAnimationKind.Till, 0.53f, 0.55f, 0.02f, walking: false).Should().BeGreaterThan(0f);
        run.Advance(ActionAnimationKind.Till, 0.51f, 0.55f, 0.02f, walking: true).Should().Be(0f);
    }

    [Fact]
    public void NoCells_WhereTheyMayNotFly()
    {
        ActContactEffects effects = new(null);
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        ActionState action = new(ActionAnimationKind.Till, 0.55f, 0.20f, Vector2.UnitX, 0U, 0);

        effects.Observe(1UL, in action, world, Vector2.Zero, Vector2.UnitX, flying: false);

        effects.Cells.Count.Should().Be(0, "Low quality and Reduce Motion draw none");
        _ = world.DidNotReceive().ChunkWorld;
    }

    [Fact]
    public void TheBestBuildToolCarried_IsTheOneInTheHand()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        ItemSlot[] bag = [new(219U, 1, 0, 1f), new(221U, 1, 0, 1f), new(220U, 1, 0, 1f)];

        rules.GetBestBuildTool(bag).Should().Be(221U);
        rules.GetBestBuildTool([]).Should().Be(0U);
    }

    [Fact]
    public void AnActThatIsNotShown_GivesNoWeaponSwing()
    {
        ActPicture.SwingSeconds(ActionAnimationKind.Till, shown: false, 0.3f).Should().Be(0f);
        ActPicture.SwingSeconds(ActionAnimationKind.SwordSlash, shown: false, 0.3f).Should().Be(0.3f);
    }

    [Fact]
    public void TheActsTool_HasNoSheenAndNoGlow()
    {
        VisualEquipmentLoadout forged = new(HeadId: 17, WeaponId: 3, WeaponUpgradeLevel: 10, WeaponEnchantLines: 4);

        ActTool.Holding(forged, 0U).Should().Be(new VisualEquipmentLoadout(HeadId: 17));
    }

    [Fact]
    public void AMovingRider_KeepsTheSaddleClip()
    {
        CompiledVectorRig rig = HeroArt.Rig("base_hero.cvg.json");
        rig.TryGetAnimation("ride_side", out CompiledVectorAnimation? saddle).Should().BeTrue();
        string? seat = ActLegs.Seat("ride_side", aboard: false, sailorClip: null);

        (CompiledVectorAnimation? legs, float _) = ActLegs.Of(
            rig, new FigureAnimator(), 1UL, ActionAnimationKind.Reach, seat, walks: true, new Vector2(120f, 0f), 1f);

        legs.Should().BeSameAs(saddle);
        ActLegs.Seat(null, aboard: true, sailorClip: null).Should().Be("idle", "a sailor stands");
        ActLegs.Seat(null, aboard: false, sailorClip: null).Should().BeNull("on foot the legs may walk");
    }

    [Fact]
    public void Dig_IsDrawnForTheThreeSecondsItLasts_AndEndsOnWalkingAway()
    {
        LocalActionState state = new(QuietFeatures.Instance);
        Dig();
        int frames = 0;
        for (; state.Action.IsActive; frames++)
        {
            state.TickAction(1f / 60f, walking: false);
        }

        (frames / 60f).Should().BeApproximately(2.8f, 0.1f);

        Dig();
        state.TickAction(1f / 60f, walking: false);
        state.TickAction(1f / 60f, walking: true);
        state.Action.IsActive.Should().BeFalse();

        void Dig() => state.Begin(ActionAnimationKind.Dig, Vector2.UnitX, 0U);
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

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 120, frame => Frame(cells, clock, colour, frame));

        window.Bytes.Should().Be(0, $"the acts run every frame ({window})");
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
