// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.PlayerFrame;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Fonts.Rendering;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The local player's frame: the power line, the way to the next realm and the wash of a hit.</summary>
public sealed class PlayerFrameTests
{
    [Theory]
    [InlineData(0UL, "0")]
    [InlineData(999UL, "999")]
    [InlineData(1_250UL, "1.2K")]
    [InlineData(5_000UL, "5K")]
    [InlineData(1_999_999UL, "1.9M")]
    [InlineData(200_000_000_000UL, "200B")]
    public void CompactPower_IsNeverRoundedUp(ulong power, string expected) => NumberText.English.Compact(power).Should().Be(expected);

    [Fact]
    public void Gauge_IsTheWayFromThisRealmToTheNext()
    {
        using BitmapFont font = UnevenFont.Create();
        IWorldReadModel world = World(power: 30_000UL);
        PlayerFrameWidget frame = new();

        frame.Step(world, 0.016f);

        frame.Tier.Should().Be(2);
        frame.Progress.Should().BeApproximately(0.5f, 0.001f);
        frame.PowerLine(font, "Aria").Should().Contain("30,000");
    }

    [Fact]
    public void Gauge_InTheLastRealm_IsFullWithoutASecondNumber()
    {
        using BitmapFont font = UnevenFont.Create();
        PlayerFrameWidget frame = new();

        frame.Step(World(power: 300_000_000_000UL), 0.016f);

        frame.Progress.Should().Be(1f);
        frame.PowerLine(font, "Aria").Should().NotContain("/");
    }

    [Fact]
    public void Gauge_BeforeTheRealmsAreSynced_IsEmpty()
    {
        PlayerFrameWidget frame = new();
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.Progression.Returns(new SyncedProgressionConfig());

        frame.Step(world, 0.016f);

        frame.Progress.Should().Be(0f);
    }

    [Theory]
    [InlineData(false, 110)]
    [InlineData(true, 40)]
    public void Hit_WashesThePortraitForAMoment(bool reduceFlashes, byte alpha)
    {
        IWorldReadModel world = World(power: 0UL);
        world.LocalPlayerHealth.Returns(100f);
        PlayerFrameWidget frame = new();
        frame.Step(world, 0.016f);
        frame.WashAlpha(reduceFlashes).Should().Be(0);

        world.LocalPlayerHealth.Returns(80f);
        frame.Step(world, 0.016f);
        frame.WashAlpha(reduceFlashes).Should().Be(alpha);

        frame.Step(world, PlayerFrameWidget.HurtSeconds);
        frame.WashAlpha(reduceFlashes).Should().Be(0);
    }

    private static IWorldReadModel World(ulong power)
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        SyncedProgressionConfig progression = new();
        progression.Apply(ShippedConfig.Catalog("progression")).Should().BeTrue();
        world.Progression.Returns(progression);
        world.LocalPlayerPower.Returns(power);
        return world;
    }
}
