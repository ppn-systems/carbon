// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Rendering.World.Fishing.Painters;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 294: what a cast looks like, moment by moment.</summary>
public sealed class FishingStoryTests
{
    private const float ArtPixel = 1.5f;
    private const int VertexBudget = 700;
    private const float FullReach = 6f;
    private const uint Minnow = 374U;
    private const uint SunBass = 379U;
    private const uint AbyssAngler = 381U;

    private static readonly Vector2 s_fisher = new(400f, 400f);
    private static readonly Direction8[] s_directions = [Direction8.East, Direction8.West, Direction8.North, Direction8.South];

    [Fact]
    public void A_nibble_is_smaller_than_a_bite_and_never_comes_early()
    {
        int nibbles = 0;
        for (uint seed = 0U; seed < 200U; seed++)
        {
            for (float age = 0f; age < 20f; age += 0.05f)
            {
                CastBeat beat = CastStory.Of(FishingPhase.None, FishingPhase.Waiting, age, seed, still: false);
                if (beat.Moment == CastMoment.Nibble)
                {
                    age.Should().BeGreaterThanOrEqualTo(NibbleSchedule.FirstSeconds);
                    nibbles++;
                }
            }
        }

        nibbles.Should().BeGreaterThan(0, "a waiting float twitches");

        CastStage stage = Stage(Direction8.East);
        _ = stage.At(FishingPhase.Waiting, CastStage.CastAt);
        CastScene nibble = default;
        for (float time = CastStage.CastAt; time < CastStage.CastAt + 12f && nibble.Beat.Moment != CastMoment.Nibble; time += 0.02f)
        {
            nibble = stage.At(FishingPhase.Waiting, time + 0.05f);
        }

        _ = stage.At(FishingPhase.Bite, CastStage.CastAt + 14f);
        CastScene bite = stage.At(FishingPhase.Bite, CastStage.CastAt + 14.1f);
        nibble.Beat.Moment.Should().Be(CastMoment.Nibble);
        CastFloat.Of(in nibble, s_fisher, s_fisher).Under.Should().BeLessThan(2).And.BeLessThan(CastFloat.Of(in bite, s_fisher, s_fisher).Under);
        Water(in nibble).Should().BeLessThan(Water(in bite), "a nibble has one small ring and no drop or mark");
    }

    [Fact]
    public void A_lost_fish_an_early_reel_and_a_call_off_look_different()
    {
        CastStage lost = Stage(Direction8.East);
        _ = lost.At(FishingPhase.Waiting, CastStage.CastAt);
        _ = lost.At(FishingPhase.Bite, CastStage.CastAt + 5f);
        _ = lost.At(FishingPhase.Missed, CastStage.CastAt + 6f);
        CastScene snapped = lost.At(FishingPhase.Missed, CastStage.CastAt + 6.3f);
        CastScene early = Stage(Direction8.East).After(FishingPhase.Missed, 0.3f);
        CastScene calledOff = Stage(Direction8.East).After(FishingPhase.Cancelled, 0.3f);

        snapped.Beat.Moment.Should().Be(CastMoment.Snap);
        early.Beat.Moment.Should().Be(CastMoment.Empty);
        calledOff.Beat.Moment.Should().Be(CastMoment.CalledOff);
        CastFloat.Of(in early, s_fisher, s_fisher).Hook.Should().BeTrue("a bare hook comes back");
        CastFloat.Of(in calledOff, s_fisher, s_fisher).Hook.Should().BeFalse();
        VertexColor[] first = Drawn(in snapped);
        VertexColor[] second = Drawn(in early);
        VertexColor[] third = Drawn(in calledOff);
        first.Should().NotEqual(second);
        second.Should().NotEqual(third);
        first.Should().NotEqual(third);
    }

    [Fact]
    public void The_shadow_grows_with_rarity()
    {
        float common = ShadowWidth(Minnow, ItemRarity.Common);
        float uncommon = ShadowWidth(SunBass, ItemRarity.Uncommon);
        float rare = ShadowWidth(AbyssAngler, ItemRarity.Rare);

        common.Should().BeLessThan(uncommon);
        uncommon.Should().BeLessThan(rare);
    }

    [Fact]
    public void A_held_catch_ends_when_the_hero_walks()
    {
        CastStage stage = Stage(Direction8.East);
        CastScene held = stage.After(FishingPhase.Caught, CastStory.LiftSeconds + 0.2f, Minnow);
        stage.Fisher += new Vector2(12f, 0f);
        CastScene walked = stage.At(FishingPhase.Caught, CastStage.CastAt + 6f + CastStory.LiftSeconds + 0.25f, Minnow);

        held.Beat.Moment.Should().Be(CastMoment.Hold);
        walked.Shows.Should().BeFalse();
    }

    [Theory]
    [InlineData(FishingPhase.Waiting)]
    [InlineData(FishingPhase.Bite)]
    public void Reduced_motion_holds_float_and_line_still(FishingPhase phase)
    {
        CastStage stage = Stage(Direction8.East, new ImpactFeelOptions(ReduceMotion: true));
        CastScene first = stage.After(phase, 1f);
        VertexColor[] drawn = Drawn(in first);

        for (float later = 1.1f; later < 12f; later += 0.37f)
        {
            CastScene scene = stage.At(phase, CastStage.CastAt + (phase == FishingPhase.Waiting ? 0f : 6f) + later);
            Drawn(in scene).Should().Equal(drawn);
        }
    }

    [Fact]
    public void A_cast_through_every_moment_allocates_nothing_in_a_frame()
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        CastStage stage = Stage(Direction8.East);
        // What the server says, second by second: every end follows a line that was out.
        FishingPhase[] said =
        [
            FishingPhase.Waiting, FishingPhase.Waiting, FishingPhase.Waiting, FishingPhase.Waiting, FishingPhase.Waiting, FishingPhase.Bite,
            FishingPhase.Caught, FishingPhase.Caught, FishingPhase.Caught,
            FishingPhase.Waiting, FishingPhase.Missed, FishingPhase.Missed,
            FishingPhase.Waiting, FishingPhase.Bite, FishingPhase.Missed, FishingPhase.Missed,
            FishingPhase.Waiting, FishingPhase.Cancelled,
            FishingPhase.Waiting, FishingPhase.Bite, FishingPhase.Fighting, FishingPhase.Fighting, FishingPhase.Lost,
        ];
        int round = said.Length * 60;
        int seen = 0;

        AllocationResult window = AllocationProbe.Measure(round, warmupIterations: round, frame =>
        {
            geometry.Clear();
            float time = CastStage.CastAt + (frame / 60f);
            CastScene scene = stage.At(said[frame / 60 % said.Length], time, AbyssAngler);
            seen |= 1 << (int)scene.Beat.Moment;
            CastPose pose = CastPoser.Of(in scene, s_fisher);
            FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in scene, s_fisher + new Vector2(pose.Bend, -24f), s_fisher, ItemRarity.Rare);
        });

        window.Bytes.Should().Be(0, window.ToString());
        foreach (CastMoment moment in Enum.GetValues<CastMoment>())
        {
            (seen & (1 << (int)moment)).Should().NotBe(0, $"{moment} is measured");
        }
    }

    [Theory]
    [InlineData(FishingPhase.Missed, false)]
    [InlineData(FishingPhase.Missed, true)]
    [InlineData(FishingPhase.Cancelled, false)]
    public void A_cast_that_is_over_lets_go_of_a_fisher_who_walks(FishingPhase end, bool afterBite)
    {
        CastStage stage = Stage(Direction8.East);
        _ = stage.At(FishingPhase.Waiting, CastStage.CastAt);
        if (afterBite)
        {
            _ = stage.At(FishingPhase.Bite, CastStage.CastAt + 5f);
        }

        _ = stage.At(end, CastStage.CastAt + 6f);
        CastScene over = stage.At(end, CastStage.CastAt + 6.2f);

        over.Poses(walking: false).Should().BeTrue("a fisher who stands sees it end in their hands");
        over.Poses(walking: true).Should().BeFalse();
        Stage(Direction8.East).After(FishingPhase.Waiting, 2f).Poses(walking: true).Should().BeTrue("a line that is out holds them");
    }

    [Fact]
    public void A_cast_stays_within_its_vertex_budget_at_full_reach()
    {
        List<string> over = [];
        foreach (Direction8 direction in s_directions)
        {
            foreach (FishingPhase phase in new[] { FishingPhase.Waiting, FishingPhase.Bite, FishingPhase.Fighting, FishingPhase.Caught, FishingPhase.Lost, FishingPhase.Missed, FishingPhase.Cancelled })
            {
                foreach (bool afterBite in new[] { false, true })
                {
                    CastStage stage = new(s_fisher, s_fisher + (direction.ToVector() * CastStage.Tile * FullReach));
                    _ = stage.At(FishingPhase.Waiting, CastStage.CastAt);
                    if (afterBite)
                    {
                        _ = stage.At(FishingPhase.Bite, CastStage.CastAt + 5f);
                    }

                    float said = CastStage.CastAt + (phase == FishingPhase.Waiting ? 0f : 6f);
                    _ = stage.At(phase, said, AbyssAngler);
                    for (float age = 0.02f; age < 9f; age += 0.03f)
                    {
                        CastScene scene = stage.At(phase, said + age, AbyssAngler);
                        int vertices = Drawn(in scene).Length;
                        if (vertices > VertexBudget)
                        {
                            over.Add($"{direction} {scene.Beat.Moment} at {age:0.00}: {vertices}");
                            break;
                        }
                    }
                }
            }
        }

        over.Should().BeEmpty();
    }

    [Fact]
    public void Low_draws_no_water_and_no_shadow()
    {
        CastScene bite = Stage(Direction8.East).After(FishingPhase.Bite, 0.2f);
        Vector2 water = bite.Water;

        using HeadlessGeometry low = new(0f);
        FishingPresenter.Draw(low.Batch, HeroArt.Library, in bite, water - new Vector2(0f, 60f), s_fisher, ItemRarity.Common);

        low.VertexCount.Should().BeGreaterThan(0);
        using HeadlessGeometry full = new(ArtPixel);
        FishingPresenter.Draw(full.Batch, HeroArt.Library, in bite, water - new Vector2(0f, 60f), s_fisher, ItemRarity.Common);
        full.VertexCount.Should().BeGreaterThan(low.VertexCount);
        foreach (VertexColor vertex in low.Vertices)
        {
            // The float is narrow: anything this far to the side of it would be a ring or a shadow.
            if (MathF.Abs(vertex.Position.Y - water.Y) < 6f)
            {
                MathF.Abs(vertex.Position.X - water.X).Should().BeLessThan(7f);
            }
        }
    }

    [Fact]
    public void Reduced_flashes_leaves_a_rare_catch_without_glints()
    {
        CastScene plain = Stage(Direction8.East).After(FishingPhase.Caught, CastStory.LiftSeconds + 0.5f, AbyssAngler);
        CastScene calm = Stage(Direction8.East, new ImpactFeelOptions(ReduceFlashes: true))
            .After(FishingPhase.Caught, CastStory.LiftSeconds + 0.5f, AbyssAngler);

        Drawn(in calm, ItemRarity.Rare).Length.Should().BeLessThan(Drawn(in plain, ItemRarity.Rare).Length);
        Drawn(in calm, ItemRarity.Rare).Should().Equal(Drawn(in calm, ItemRarity.Common));
    }

    private static CastStage Stage(Direction8 direction, ImpactFeelOptions? feel = null) =>
        new(s_fisher, s_fisher + (direction.ToVector() * CastStage.Tile * 3f), feel);

    private static VertexColor[] Drawn(in CastScene scene, ItemRarity rarity = ItemRarity.Common)
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in scene, s_fisher + new Vector2(10f, -20f), s_fisher, rarity);
        return geometry.Vertices.ToArray();
    }

    private static int Water(in CastScene scene)
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        FishingWaterPainter.Draw(geometry.Batch, in scene);
        return geometry.VertexCount;
    }

    private static float ShadowWidth(uint fish, ItemRarity rarity)
    {
        CastScene drawnIn = Stage(Direction8.East).After(FishingPhase.Caught, 0.1f, fish);
        using HeadlessGeometry geometry = new(ArtPixel);
        FishShadowPainter.Draw(geometry.Batch, in drawnIn, Vector2.UnitX, rarity);
        float left = float.MaxValue;
        float right = float.MinValue;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            left = MathF.Min(left, vertex.Position.X);
            right = MathF.Max(right, vertex.Position.X);
        }

        return right - left;
    }
}
