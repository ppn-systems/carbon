// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>A flyer's body (ADR-078).</summary>
public sealed class CreativeBodyTests
{
    private const float Flight = CreativeColliders.FlightVisualHeight;

    [Fact]
    public void ColliderFor_Flying_PassesEverything_AndWalkingAgainIsSolidAndSwims()
    {
        Collider2D walking = new(ColliderKind.Circle, 8f, default, false, 4U, 1U);

        CreativeBody.ColliderFor(walking, flying: true).Should().Be(walking with { Mask = 0U });
        CreativeBody.ColliderFor(walking with { Mask = 0U }, flying: false)
            .Should().Be(walking with { Mask = uint.MaxValue & ~TerrainMask.DeepWater });
    }

    [Fact]
    public void TryAdjustJump_FlyingInMidJump_DropsTheArcAndLiftsFromItsHeight()
    {
        JumpComponent jump = new() { DurationSeconds = 0.5f, ElapsedSeconds = 0.25f, PeakHeight = 20f, VisualHeight = 3f, CooldownRemaining = 1f };

        CreativeBody.TryAdjustJump(ref jump, flying: true).Should().BeTrue();

        jump.Should().Be(new JumpComponent { PeakHeight = 20f, PreviousVisualHeight = 20f, VisualHeight = Flight });
    }

    [Fact]
    public void TryAdjustJump_OfAFlyerAlreadyAloft_ChangesNothing()
    {
        JumpComponent jump = new() { PreviousVisualHeight = Flight, VisualHeight = Flight };

        CreativeBody.TryAdjustJump(ref jump, flying: true).Should().BeFalse();
    }

    [Fact]
    public void TryAdjustJump_WalkingAgain_ComesDownFromItsHeight_ButNotOutOfAJump()
    {
        JumpComponent aloft = new() { PreviousVisualHeight = Flight, VisualHeight = Flight };
        CreativeBody.TryAdjustJump(ref aloft, flying: false).Should().BeTrue();
        aloft.Should().Be(new JumpComponent { PreviousVisualHeight = Flight });

        JumpComponent jumping = new() { DurationSeconds = 0.5f, ElapsedSeconds = 0.1f, VisualHeight = 5f };
        CreativeBody.TryAdjustJump(ref jumping, flying: false).Should().BeFalse();
        jumping.VisualHeight.Should().Be(5f);

        JumpComponent grounded = default;
        CreativeBody.TryAdjustJump(ref grounded, flying: false).Should().BeFalse();
    }
}
