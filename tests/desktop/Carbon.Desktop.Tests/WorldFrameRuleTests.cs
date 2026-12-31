// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rules of a world frame that need no device (prompt 316 D2, D6).</summary>
public sealed class WorldFrameRuleTests
{
    [Theory]
    [InlineData(10f, 10f, true)]
    [InlineData(0f, 0f, true)]
    [InlineData(100f, 50f, true)]
    [InlineData(100.5f, 25f, false)]
    [InlineData(50f, -0.5f, false)]
    public void ViewBounds_Holds_WithItsEdges(float x, float y, bool held) =>
        new ViewBounds(0f, 0f, 100f, 50f).Holds(new Vector2(x, y)).Should().Be(held);

    [Theory]
    [InlineData(-8f, 25f, 8f, true)]
    [InlineData(-8.5f, 25f, 8f, false)]
    [InlineData(50f, 58f, 8f, true)]
    [InlineData(109f, 25f, 8f, false)]
    public void ViewBounds_Reaches_APlaceWithItsMargin(float x, float y, float margin, bool reached) =>
        new ViewBounds(0f, 0f, 100f, 50f).Reaches(new Vector2(x, y), margin).Should().Be(reached);

    [Fact]
    public void ViewBounds_OfARectangle_EndsAtPositionPlusSize_AndGrowsEveryEdge()
    {
        ViewBounds view = ViewBounds.Of(new RectangleF(1f, 2f, 10f, 20f));

        view.Should().Be(new ViewBounds(1f, 2f, 11f, 22f));
        view.Grown(3f).Should().Be(new ViewBounds(-2f, -1f, 14f, 25f));
        view.Rect.Should().Be(new RectangleF(1f, 2f, 10f, 20f));
        view.Centre.Should().Be(new Vector2(6f, 12f));
    }

    [Theory]
    [InlineData(EntityKind.Monster, MonsterRank.Normal, 0, 1f, null)]
    [InlineData(EntityKind.Monster, MonsterRank.Elite, 0, 1f, 72f)]
    [InlineData(EntityKind.Monster, MonsterRank.Boss, 0, 1f, 150f)]
    [InlineData(EntityKind.Monster, MonsterRank.Boss, 0, 0f, null)]
    [InlineData(EntityKind.Pet, MonsterRank.Normal, (int)PetTrait.Glow, 0f, 130f)]
    [InlineData(EntityKind.Player, MonsterRank.Boss, 0, 1f, null)]
    public void MonsterRankLight_ByKindRankAndShare(EntityKind kind, MonsterRank rank, int trait, float share, float? radius)
    {
        RemoteEntityView figure = new(1UL, kind, "a", new Vector2(10f, 20f), Vector2.Zero, 8f, 1f, 1f, Rank: rank)
        {
            WeaponUpgradeLevel = (byte)trait,
        };

        bool lit = MonsterRankLight.TryGet(in figure, share, 0f, out PointLight light);

        lit.Should().Be(radius is not null);
        if (radius is float expected)
        {
            light.Radius.Should().BeApproximately(expected * (rank == MonsterRank.Boss && kind == EntityKind.Monster ? 0.85f : 1f), 0.001f);
            light.Position.Should().Be(new Vector2(10f, 12f));
        }
    }

    [Theory]
    [InlineData(EntityKind.Monster, 0.2f, 0f, 0.2f)]
    [InlineData(EntityKind.Monster, 0.2f, 0.3f, 0.3f)]
    [InlineData(EntityKind.Player, 0.2f, 0f, 0f)]
    public void StruckFigure_TakesTheLongerHitWindow(EntityKind kind, float window, float told, float shown)
    {
        RemoteEntityView figure = new(1UL, kind, "a", Vector2.Zero, Vector2.Zero, 8f, 1f, 1f) { HitFlashRemaining = told };

        StruckFigure.Of(in figure, window).HitFlashRemaining.Should().Be(shown);
    }

    [Theory]
    [InlineData(WorldKind.Overworld, true)]
    [InlineData(WorldKind.TownHub, false)]
    [InlineData(WorldKind.Dungeon, false)]
    public void BiomeLook_IsForWorldsWithoutALightOfTheirOwn(WorldKind kind, bool has) => BiomeLook.Has(kind).Should().Be(has);

    // A blow just struck: a tree shakes its trunk, a bush squashes, a rock glints; reduced motion and Low move nothing.
    [Theory]
    [InlineData(MapPropKind.OakTree, false, false, false, true, false, false)]
    [InlineData(MapPropKind.Bush, false, false, false, false, true, false)]
    [InlineData(MapPropKind.IronVein, false, false, false, true, false, true)]
    [InlineData(MapPropKind.IronVein, false, false, true, true, false, false)]
    [InlineData(MapPropKind.OakTree, true, false, false, false, false, false)]
    [InlineData(MapPropKind.OakTree, false, true, false, false, false, false)]
    public void StruckPropLook_ByKindAndOptions(
        MapPropKind kind, bool reduceMotion, bool plain, bool reduceFlashes, bool pushed, bool squashed, bool shines)
    {
        MapProp prop = MapProp.Create(kind, new PropSite((0, 0), new Vector2(0f, 0f)), 8f, isSolid: false, default);
        PropHitState hit = new(PropImpactPresenter.ShakeSeconds - 0.04f, 1f, 1);
        ImpactFeelOptions feel = new(ReduceMotion: reduceMotion, ReduceFlashes: reduceFlashes);

        StruckLook look = StruckPropLook.Of(in prop, struck: true, in hit, feel, plain, 1f);

        look.HitFlash.Should().BeGreaterThan(0f);
        (look.Trunk != Vector2.Zero).Should().Be(pushed);
        (look.ScaleY != 1f).Should().Be(squashed);
        (look.Shine > 0f).Should().Be(shines);
    }

    [Fact]
    public void StruckPropLook_WithNoBlow_StandsStill()
    {
        MapProp bush = MapProp.Create(MapPropKind.Bush, new PropSite((0, 0), new Vector2(0f, 0f)), 8f, isSolid: false, default);
        PropHitState none = default;

        StruckPropLook.Of(in bush, struck: false, in none, default, plain: false, 1f)
            .Should().Be(new StruckLook(Vector2.Zero, 0f, 0f, 1f, 0f));
    }

    [Fact]
    public void GrassBend_KeepsTheFeetNearestTheMiddle()
    {
        GrassBend grass = new();
        grass.Clear(Vector2.Zero);
        for (int i = 0; i < GrassBend.MaxFeet; i++)
        {
            grass.Add(new Vector2(100f + i, 0f));
        }

        grass.Add(new Vector2(1f, 0f));
        grass.Add(new Vector2(1000f, 0f));

        grass.Feet.Length.Should().Be(GrassBend.MaxFeet);
        grass.Feet.ToArray().Should().Contain(new Vector2(1f, 0f)).And.NotContain(new Vector2(1000f, 0f))
            .And.NotContain(new Vector2(100f + GrassBend.MaxFeet - 1, 0f), "the farthest gave way");
    }

    [Fact]
    public void WorldPreset_ResolvesAgainOnlyFromWhatItIsTold()
    {
        WorldPreset chosen = new(qualityOverride: null) { Choice = GraphicsQuality.High };
        WorldPreset forced = new("low") { Choice = GraphicsQuality.High };

        chosen.Quality.Should().Be(GraphicsQuality.High);
        chosen.Plan.Should().Be(PostPassPlan.For(GraphicsQuality.High));
        forced.Quality.Should().Be(GraphicsQuality.Low);
        forced.Found("anything");
        forced.Quality.Should().Be(GraphicsQuality.Low);
    }
}
