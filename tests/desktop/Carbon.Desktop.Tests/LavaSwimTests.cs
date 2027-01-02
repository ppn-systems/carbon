// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Water;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How high the beasts of the lava ride in it (ADR-227 D10): never on top of it.</summary>
public sealed class LavaSwimTests
{
    private const float Height = 46f;
    private const float Draught = 0.36f;

    [Fact]
    public void SwimmingMelt_FromTheShoreInwards_SitsDeeperStepByStep()
    {
        float edge = WadingRenderer.SwimmingMelt(0.22f, Draught, Height, 14f).Sink;
        float middle = WadingRenderer.SwimmingMelt(0.5f, Draught, Height, 14f).Sink;
        float deep = WadingRenderer.SwimmingMelt(1f, Draught, Height, 14f).Sink;

        edge.Should().BeGreaterThan(0f).And.BeLessThan(middle);
        middle.Should().BeLessThan(deep);
        deep.Should().BeApproximately(Draught * Height, 0.001f);
    }

    [Fact]
    public void Posed_Hidden_LeavesItToThePose_AndASlamRearsItUp()
    {
        WadingRenderer.Wade deep = WadingRenderer.SwimmingMelt(1f, Draught, Height, 14f);
        RemoteEntityView view = new(1UL, EntityKind.Monster, string.Empty, default, default, 14f, 100f, 100f);

        RemoteEntityView hidden = view with { VisualEffects = ActorVisualEffectMask.Hidden };
        RemoteEntityView rearing = view with
        {
            Attack = new AttackPhaseView(AttackKind.Melee, AttackPhase.Windup, 1f, default, default, 66f, System.MathF.PI, AttackAreaShape.Circle),
        };

        LavaSwim.Posed(in deep, in hidden, 0f, still: true).Sink.Should().Be(0f);
        LavaSwim.Posed(in deep, in rearing, 0f, still: true).Sink.Should().BeApproximately(deep.Sink * 0.8f, 0.001f);
        LavaSwim.Posed(in deep, in view, 0f, still: true).Sink.Should().Be(deep.Sink);
    }

    [Fact]
    public void SurfaceCurve_IsLowestInTheMiddle_AndHigherAtBothEnds()
    {
        System.Span<Vector2> curve = stackalloc Vector2[SurfaceCurve.Points];
        SurfaceCurve.Fill(curve, 10f, 50f, 100f, 0f, 1U, still: true);

        SurfaceCurve.At(curve, 30f).Should().BeGreaterThan(SurfaceCurve.At(curve, 10f) + 4f);
        SurfaceCurve.At(curve, 10f).Should().BeApproximately(SurfaceCurve.At(curve, 50f), 0.001f);
        SurfaceCurve.At(curve, 0f).Should().Be(SurfaceCurve.At(curve, 10f));
    }

    [Theory]
    [InlineData("walk")]
    [InlineData("attack_slam")]
    [InlineData("attack_leap")]
    public void Clip_OfASwimmer_LiftsNoLegs(string clip)
    {
        WadingRenderer.Wade deep = WadingRenderer.SwimmingMelt(1f, Draught, Height, 14f);
        WadingRenderer.Wade dry = default;

        LavaSwim.Clip(in deep, clip).Should().Be("idle");
        LavaSwim.Clip(in dry, clip).Should().Be(clip);
    }

    [Fact]
    public void Sinking_OfTheDead_GoesOnUntilNothingIsLeft()
    {
        WadingRenderer.Wade deep = WadingRenderer.SwimmingMelt(1f, Draught, Height, 14f);

        LavaSwim.Sinking(in deep, 0f, Height).Sink.Should().Be(deep.Sink);
        LavaSwim.Sinking(in deep, 2f, Height).Sink.Should().BeApproximately(Height, 0.001f);
    }
}
