// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters.Equipment;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Definitions;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 217: the rod, the line and the float, from what the server says and nothing else.</summary>
public sealed class FishingTests
{
    private static readonly ChunkWorld2D s_sea = FlatGround.Water(reach: 64);

    private const float ArtPixel = 1.5f;
    private const float Tile = 32f;
    private const uint Minnow = 374U;

    private static readonly Vector2 s_fisher = new(200f, 200f);

    [Theory]
    [InlineData(371U)]
    [InlineData(372U)]
    [InlineData(373U)]
    public void Line_BeginsAtTheDrawnTip_EveryWay(uint rodId)
    {
        CompiledItemVectorArt rod = Item(rodId);
        rod.HeldRest.Should().Be(HeldRestStyle.Rod);
        CompiledVectorRig hero = HeroArt.Rig("base_hero.cvg.json");

        foreach (Direction8 direction in Enum.GetValues<Direction8>())
        {
            CastStage stage = new(s_fisher, s_fisher + (direction.ToVector() * Tile * 3f));
            CastScene scene = stage.After(FishingPhase.Waiting, 2f);
            CastPose pose = CastPoser.Of(in scene, s_fisher);

            using HeadlessGeometry figure = new(ArtPixel);
            HeldTip tip = new();
            VectorRigRenderer.DrawEntityRig(figure.Batch, hero, s_fisher, scene.Facing, pose.Clip!, 0f, isNormalized: false,
                equippedItem: rod, art: HeroArt.Library, heldTipAngle: pose.RodAngle, heldTip: tip, heldBend: pose.Bend);
            using HeadlessGeometry line = new(ArtPixel);
            FishingPresenter.Draw(line.Batch, HeroArt.Library, in scene, tip.Position!.Value, s_fisher, ItemRarity.Common);

            Nearest(figure, tip.Position.Value).Should().BeLessThanOrEqualTo(ArtPixel * 1.5f, $"the tip is where the rod is drawn, {direction}");
            Nearest(line, tip.Position.Value).Should().BeLessThanOrEqualTo(ArtPixel * 1.5f, $"the line starts there, {direction}");
            (tip.Position.Value.Y - s_fisher.Y).Should().BeLessThan(-12f, $"the tip is up, {direction}");
        }
    }

    [Fact]
    public void NoRodInHand_DownRidingOrAboard_DrawsNothing()
    {
        SyncedItemCatalog items = new StillWorld().Items;
        items.Rules.Items.TryGet(372U, out ItemArchetype? rod).Should().BeTrue();
        items.Rules.Items.TryGet(3U, out ItemArchetype? other).Should().BeTrue();
        CastDirector.HoldsRod(rod, downed: false, riding: false, aboard: false).Should().BeTrue();
        CastDirector.HoldsRod(rod, downed: true, riding: false, aboard: false).Should().BeFalse();
        CastDirector.HoldsRod(rod, downed: false, riding: true, aboard: false).Should().BeFalse();
        CastDirector.HoldsRod(rod, downed: false, riding: false, aboard: true).Should().BeFalse();
        CastDirector.HoldsRod(other, downed: false, riding: false, aboard: false).Should().BeFalse();

        FishingView view = new(FishingPhase.Waiting, 9, 6);
        CastScene scene = new CastDirector().Prepare(in view, s_fisher, Tile, false, ImpactFeelOptions.Default, 1f);
        using HeadlessGeometry geometry = new(ArtPixel);
        FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in scene, s_fisher, s_fisher, ItemRarity.Common);

        scene.Shows.Should().BeFalse();
        geometry.VertexCount.Should().Be(0);
    }

    [Fact]
    public void Float_GoesThroughItsLife_FromThePacketsAlone()
    {
        CastStage stage = Stage();

        CastScene cast = stage.At(FishingPhase.Waiting, 10f);
        CastScene flying = stage.At(FishingPhase.Waiting, 10f + CastStory.WindSeconds + (CastStory.FlightSeconds * 0.5f));
        CastScene waiting = stage.At(FishingPhase.Waiting, 11f);
        CastScene bite = stage.At(FishingPhase.Bite, 14f);
        CastScene biting = stage.At(FishingPhase.Bite, 14.5f);
        CastScene caught = stage.At(FishingPhase.Caught, 15f, Minnow);
        CastScene held = stage.At(FishingPhase.Caught, 15f + CastStory.LiftSeconds + 0.1f, Minnow);
        CastScene gone = stage.At(FishingPhase.Caught, 15f + CastStory.LiftSeconds + CastStory.HoldSeconds + 0.1f, Minnow);

        cast.Beat.Moment.Should().Be(CastMoment.Throw);
        flying.Beat.Moment.Should().Be(CastMoment.Throw);
        flying.Beat.Progress.Should().BeApproximately(
            (CastStory.WindSeconds + (CastStory.FlightSeconds * 0.5f)) / CastStory.LandsAfter(still: false), 0.01f);
        waiting.Beat.Moment.Should().Be(CastMoment.Wait);
        CastFloat.Of(in waiting, s_fisher, s_fisher).Under.Should().BeInRange(0, 1);
        bite.Beat.Moment.Should().Be(CastMoment.Bite);
        biting.Beat.Progress.Should().Be(1f, "the line is taut by then");
        CastFloat.Of(in biting, s_fisher, s_fisher).Under.Should().BeGreaterThanOrEqualTo(3);
        MathF.Abs(CastPoser.Of(in biting, s_fisher).RodAngle - CastPoser.Of(in waiting, s_fisher).RodAngle)
            .Should().BeApproximately(CastPoser.BiteDip * MathF.PI / 180f, 0.001f, "a fish pulls the rod");
        caught.Beat.Moment.Should().Be(CastMoment.Lift);
        caught.ItemId.Should().Be(Minnow, "the fish is the one the packet names");
        held.Beat.Moment.Should().Be(CastMoment.Hold);
        held.Facing.Should().Be(Direction8.South, "a catch is shown to who looks on");
        gone.Shows.Should().BeFalse();
    }

    [Theory]
    [InlineData(FishingPhase.Missed, CastStory.EmptySeconds)]
    [InlineData(FishingPhase.Cancelled, CastStory.CalledOffSeconds)]
    public void Line_IsWoundIn_WhenTheCastEndsWithoutAFish(FishingPhase end, float lasts)
    {
        CastStage stage = Stage();
        _ = stage.At(FishingPhase.Waiting, 10f);

        CastScene ended = stage.At(end, 12f);
        CastScene later = stage.At(end, 12.01f + lasts);

        ended.Beat.Moment.Should().Be(end == FishingPhase.Missed ? CastMoment.Empty : CastMoment.CalledOff);
        ended.Beat.Progress.Should().Be(0f);
        later.Shows.Should().BeFalse();
    }

    [Fact]
    public void AnEndNobodySawBegin_ShowsNothing() =>
        Stage().At(FishingPhase.Caught, 10f, Minnow).Shows.Should().BeFalse();

    [Fact]
    public void ReducedMotion_HoldsOnePose_AtAnyTime()
    {
        CastStage stage = Stage(new ImpactFeelOptions(ReduceMotion: true));
        CastScene first = stage.At(FishingPhase.Waiting, 10f);
        CastScene later = stage.At(FishingPhase.Waiting, 13.1f);

        first.Beat.Moment.Should().Be(CastMoment.Wait, "nothing flies");
        CastFloat.Of(in later, s_fisher, s_fisher).Should().Be(CastFloat.Of(in first, s_fisher, s_fisher));
        CastPoser.Of(in later, s_fisher).Should().Be(CastPoser.Of(in first, s_fisher));
    }

    [Fact]
    public void TenBoatsAndALine_AllocateNothing()
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        BoatStage[] boats = new BoatStage[10];
        for (int i = 0; i < boats.Length; i++)
        {
            boats[i] = new BoatStage();
        }

        CompiledRideArt wood = BoatStage.Boat(BoatStage.Rowing);
        CompiledRideArt sail = BoatStage.Boat(BoatStage.Sailing);
        CastStage fisher = Stage();

        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, frame =>
        {
            geometry.Clear();
            float time = 10f + (frame / 60f);
            for (int i = 0; i < boats.Length; i++)
            {
                BoatScene boat = boats[i].Frame((i & 1) == 0 ? wood : sail, time, velocity: new Vector2(90f, 0f), foot: new Vector2(200f + (frame % 200), 40f * i));
                BoatWakePainter.Draw(geometry.Batch, boats[i].Choreography.Wake, s_sea, time, false);
                BoatPresenter.DrawBehind(geometry.Batch, in boat, s_sea);
                BoatPresenter.DrawFront(geometry.Batch, in boat, s_sea);
            }

            CastScene line = fisher.At((frame / 100 % 2) == 0 ? FishingPhase.Waiting : FishingPhase.Bite, time);
            FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in line, s_fisher + new Vector2(20f, -24f), s_fisher, ItemRarity.Common);
        });

        window.Bytes.Should().Be(0, window.ToString());
    }

    private static CastStage Stage(ImpactFeelOptions? feel = null) => new(s_fisher, new Vector2(9.5f * Tile, 6.5f * Tile), feel);

    private static CompiledItemVectorArt Item(uint id)
    {
        HeroArt.Library.TryGetItem(id, out CompiledItemVectorArt? art).Should().BeTrue();
        return art!;
    }

    private static float Nearest(HeadlessGeometry geometry, Vector2 point)
    {
        float best = float.MaxValue;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            best = MathF.Min(best, Vector2.Distance(new Vector2(vertex.Position.X, vertex.Position.Y), point));
        }

        return best;
    }
}
