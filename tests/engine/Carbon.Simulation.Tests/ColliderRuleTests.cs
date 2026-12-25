// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>Which collider counts for what.</summary>
public sealed class ColliderRuleTests
{
    [Theory]
    [InlineData(ColliderKind.Circle, false, uint.MaxValue, true, false, true)]
    [InlineData(ColliderKind.Aabb, false, uint.MaxValue, true, false, true)]
    [InlineData(ColliderKind.Circle, false, 0U, true, true, false)]
    [InlineData(ColliderKind.Circle, true, uint.MaxValue, false, false, false)]
    [InlineData(ColliderKind.None, false, uint.MaxValue, false, false, false)]
    public void Properties_ByShapeTriggerAndMask_AnswerWhetherTheBodyIsSolid(
        ColliderKind kind,
        bool trigger,
        uint mask,
        bool solid,
        bool noClip,
        bool blocks)
    {
        Collider2D collider = new(kind, Radius: 4f, IsTrigger: trigger, Mask: mask);

        (collider.IsSolid, collider.IsNoClip, collider.BlocksOnWorld).Should().Be((solid, noClip, blocks));
    }

    [Theory]
    [InlineData(1U, 1U, 1U, 1U, false, true)]
    [InlineData(1U, 2U, 2U, 1U, false, true)]
    [InlineData(1U, 1U, 2U, 1U, false, false)]
    [InlineData(1U, 2U, 2U, 2U, false, false)]
    [InlineData(1U, 0U, 1U, 1U, false, false)]
    [InlineData(1U, 1U, 1U, 1U, true, false)]
    public void Collide_ByLayersAndMasks_NeedsBothToAcceptTheOther(uint layerA, uint maskA, uint layerB, uint maskB, bool secondIsTrigger, bool expected)
    {
        Collider2D first = new(ColliderKind.Circle, Radius: 4f, Layer: layerA, Mask: maskA);
        Collider2D second = new(ColliderKind.Circle, Radius: 4f, IsTrigger: secondIsTrigger, Layer: layerB, Mask: maskB);

        Collider2DMath.Collide(in first, in second).Should().Be(expected);
        Collider2DMath.Collide(in second, in first).Should().Be(expected);
    }

    [Theory]
    [InlineData(ColliderKind.Circle, false, 2U, 2U, false, true)]
    [InlineData(ColliderKind.Circle, false, 2U, 1U, false, false)]
    [InlineData(ColliderKind.Circle, true, 2U, 2U, false, false)]
    [InlineData(ColliderKind.Circle, true, 2U, 2U, true, true)]
    [InlineData(ColliderKind.None, false, 2U, 2U, true, false)]
    public void IsSeenBy_ByLayerAndTrigger_AnswersTheQuery(ColliderKind kind, bool trigger, uint layer, uint asked, bool triggers, bool expected)
    {
        Collider2D collider = new(kind, Radius: 4f, IsTrigger: trigger, Layer: layer, Mask: 0U);

        Collider2DMath.IsSeenBy(in collider, asked, triggers).Should().Be(expected);
    }

    [Theory]
    [InlineData(ColliderKind.Circle)]
    [InlineData(ColliderKind.Aabb)]
    public void ResolveAgainst_ByShape_PushesTheBodyAsTheWorldPushesThatShape(ColliderKind kind)
    {
        Testing.TileObstacleGrid walls = new(10, 10, 32f);
        walls.SetSolid(1, 1, true); // X and Y 32 to 64
        Aabb2D box = new(new Vector2(-2f, -2f), new Vector2(2f, 10f));
        Collider2D collider = new(kind, Radius: 6f, Box: box);
        Vector2 start = new(48f, 28f);
        Vector2 expected = start;
        _ = kind == ColliderKind.Circle
            ? walls.ResolveCircle(ref expected, 6f, out _)
            : walls.ResolveAabb(ref expected, in box, out _);
        Vector2 position = start;

        bool pushed = Collider2DMath.ResolveAgainst(in collider, walls, ref position, out _);

        pushed.Should().BeTrue();
        position.Should().Be(expected).And.NotBe(start);
    }
}
