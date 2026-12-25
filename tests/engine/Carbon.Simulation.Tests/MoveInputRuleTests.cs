// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Movement;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>What one move input does to a mover, the same for the tick and for the client's replay.</summary>
public sealed class MoveInputRuleTests
{
    [Theory]
    // mask, jump asked, hull speed, jumps, speed along x, afloat
    [InlineData(uint.MaxValue, false, 0f, false, 50f, false)]
    [InlineData(uint.MaxValue, true, 0f, true, 50f, false)]
    [InlineData(uint.MaxValue, false, 2f, false, 200f, true)]
    [InlineData(0U, true, 0f, false, 100f, false)]
    [InlineData(0U, false, 2f, false, 100f, false)]
    public void Apply_ByMaskJumpAndBoat_SetsTheMover(uint mask, bool jump, float hull, bool jumps, float speed, bool afloat)
    {
        MoverState mover = new() { HasCollider = true, Collider = new Collider2D(ColliderKind.Circle, Radius: 4f, Mask: mask) };

        MoveInputEffect effect = MoveInputRule.Apply(new MoveIntent(Vector2.UnitX, 100f, jump, hull), Vector2.Zero, 0f, new Water(), ref mover);

        effect.Should().Be(new MoveInputEffect(jumps, Steered: true));
        mover.Jump.IsAirborne.Should().Be(jumps);
        TerrainMask.IsJumping(mover.Collider.Mask).Should().Be(jumps || mask == 0U);
        mover.Velocity.Should().Be(new Vector2(speed, 0f));
        mover.Afloat.Should().Be(afloat);
    }

    [Fact]
    public void Apply_NoDirectionOnAMoverThatDrags_LeavesItsVelocity()
    {
        MoverState mover = new() { Velocity = new Vector2(30f, 0f), Afloat = true };

        MoveInputEffect effect = MoveInputRule.Apply(new MoveIntent(Vector2.Zero, 100f), Vector2.Zero, 5f, new Water(), ref mover);

        effect.Should().Be(new MoveInputEffect(Jumped: false, Steered: false));
        mover.Velocity.Should().Be(new Vector2(30f, 0f));
        mover.Afloat.Should().BeTrue();
    }

    // Water that halves a walker's speed and floats a boat.
    private sealed class Water : IWorldPhysics2D
    {
        public float GetMoveSpeedMultiplier(Vector2 worldPosition) => 0.5f;

        public bool FloatsHull(Vector2 worldPosition) => true;

        public bool ResolveCircleCollision(ref Vector2 position, float radius, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            return false;
        }

        public bool ResolveAabbCollision(ref Vector2 position, in Aabb2D localBox, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            return false;
        }

        public bool Raycast(in Ray2D ray, out RaycastHit2D hit)
        {
            hit = default;
            return false;
        }
    }
}
