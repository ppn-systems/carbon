// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Items.Definitions;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Testing;
using Carbon.Maps.Streaming;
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
            Vector2 water = s_fisher + (direction.ToVector() * Tile * 3f);
            FishingView view = new(FishingPhase.Waiting, (int)MathF.Floor(water.X / Tile), (int)MathF.Floor(water.Y / Tile));
            FishingChoreography choreography = new();
            _ = choreography.Prepare(default, s_fisher, Tile, true, ImpactFeelOptions.Default, 1f);
            _ = choreography.Prepare(in view, s_fisher, Tile, true, ImpactFeelOptions.Default, 2f);
            FishingScene scene = choreography.Prepare(in view, s_fisher, Tile, true, ImpactFeelOptions.Default, 3f);

            using HeadlessGeometry figure = new(ArtPixel);
            HeldTip tip = new();
            VectorRigRenderer.DrawEntityRig(figure.Batch, hero, s_fisher, scene.Facing, scene.Clip!, 0f, isNormalized: false,
                equippedItem: rod, art: HeroArt.Library, heldTipAngle: scene.RodAngle, heldTip: tip);
            using HeadlessGeometry line = new(ArtPixel);
            FishingPresenter.Draw(line.Batch, HeroArt.Library, in scene, tip.Position!.Value, s_fisher);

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
        FishingChoreography.HoldsRod(rod, downed: false, riding: false, aboard: false).Should().BeTrue();
        FishingChoreography.HoldsRod(rod, downed: true, riding: false, aboard: false).Should().BeFalse();
        FishingChoreography.HoldsRod(rod, downed: false, riding: true, aboard: false).Should().BeFalse();
        FishingChoreography.HoldsRod(rod, downed: false, riding: false, aboard: true).Should().BeFalse();
        FishingChoreography.HoldsRod(other, downed: false, riding: false, aboard: false).Should().BeFalse();

        FishingView view = new(FishingPhase.Waiting, 9, 6);
        FishingScene scene = new FishingChoreography().Prepare(in view, s_fisher, Tile, false, ImpactFeelOptions.Default, 1f);
        using HeadlessGeometry geometry = new(ArtPixel);
        FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in scene, s_fisher, s_fisher);

        scene.Shows.Should().BeFalse();
        geometry.VertexCount.Should().Be(0);
    }

    [Fact]
    public void Float_GoesThroughItsLife_FromThePacketsAlone()
    {
        Fisher fisher = new();

        FishingScene cast = fisher.At(FishingPhase.Waiting, 10f);
        FishingScene flying = fisher.At(FishingPhase.Waiting, 10f + (FishingFloat.FlightSeconds * 0.5f));
        FishingScene waiting = fisher.At(FishingPhase.Waiting, 12f);
        FishingScene bite = fisher.At(FishingPhase.Bite, 14f);
        FishingScene caught = fisher.At(FishingPhase.Caught, 15f, Minnow);
        FishingScene leaping = fisher.At(FishingPhase.Caught, 15f + (FishingFloat.CatchSeconds * 0.5f), Minnow);
        FishingScene landed = fisher.At(FishingPhase.Caught, 16f, Minnow);

        cast.Flight.Should().Be(0f);
        flying.Flight.Should().BeApproximately(0.5f, 0.01f);
        waiting.Flight.Should().Be(1f);
        waiting.Under.Should().BeInRange(0, 1);
        waiting.Bite.Should().BeFalse();
        bite.Bite.Should().BeTrue();
        bite.Under.Should().BeGreaterThanOrEqualTo(3);
        MathF.Abs(bite.RodAngle!.Value - waiting.RodAngle!.Value).Should().BeApproximately(FishingRodAim.BiteBend * MathF.PI / 180f, 0.001f);
        caught.Leap.Should().Be(0f);
        caught.ItemId.Should().Be(Minnow, "the fish is the one the packet names");
        leaping.Leap.Should().BeApproximately(0.5f, 0.01f);
        landed.Shows.Should().BeFalse();
    }

    [Theory]
    [InlineData(FishingPhase.Missed)]
    [InlineData(FishingPhase.Cancelled)]
    public void Line_IsWoundIn_WhenTheCastEndsWithoutAFish(FishingPhase end)
    {
        Fisher fisher = new();
        _ = fisher.At(FishingPhase.Waiting, 10f);

        FishingScene ended = fisher.At(end, 12f);
        FishingScene later = fisher.At(end, 12.01f + FishingFloat.ReelSeconds);

        ended.Reel.Should().Be(0f);
        ended.Leap.Should().BeNegative();
        later.Shows.Should().BeFalse();
    }

    [Fact]
    public void AnEndNobodySawBegin_ShowsNothing() =>
        new Fisher().At(FishingPhase.Caught, 10f, Minnow).Shows.Should().BeFalse();

    [Fact]
    public void ReducedMotion_HoldsOnePose_AtAnyTime()
    {
        Fisher fisher = new(new ImpactFeelOptions(ReduceMotion: true));
        FishingScene first = fisher.At(FishingPhase.Waiting, 10f);
        FishingScene later = fisher.At(FishingPhase.Waiting, 10.9f);

        first.Flight.Should().Be(1f, "nothing flies");
        later.Under.Should().Be(first.Under);
        later.RodAngle.Should().Be(first.RodAngle);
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
        Fisher fisher = new();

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

            FishingScene line = fisher.At((frame / 100 % 2) == 0 ? FishingPhase.Waiting : FishingPhase.Bite, time);
            FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in line, s_fisher + new Vector2(20f, -24f), s_fisher);
        });

        window.Bytes.Should().Be(0, window.ToString());
    }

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

    private sealed class Fisher(ImpactFeelOptions? feel = null)
    {
        private readonly FishingChoreography _choreography = new();
        private readonly ImpactFeelOptions _feel = feel ?? ImpactFeelOptions.Default;

        public FishingScene At(FishingPhase phase, float time, uint itemId = 0U)
        {
            FishingView view = new(phase, 9, 6, itemId);
            return _choreography.Prepare(in view, s_fisher, Tile, true, _feel, time);
        }
    }
}
