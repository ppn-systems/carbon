// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

public sealed class AimLandingTests
{
    [Theory]
    [InlineData(100f, null, 100f)] // open ground: the whole way
    [InlineData(100f, 70f, 58f)] // stopped: 12 short of what stops the body
    [InlineData(100f, 5f, 0f)] // nearer than that: stays
    [InlineData(1f, null, 0f)] // too short to be a dash
    public void Dash_LandsShortOfWhatStopsTheBody(float distance, float? wall, float travelled)
    {
        FakePhysics physics = new() { HitDistance = wall };

        Vector2 landing = AimLanding.Dash(physics, new Vector2(10f, 20f), new Vector2(0f, 3f), distance, 9U);

        landing.Should().Be(new Vector2(10f, 20f + travelled));
        if (distance > 1f)
        {
            physics.WayRay.Should().Be((110f, 9U), "the way is looked at 10 past the distance, with the body's mask");
        }
    }

    [Theory]
    [InlineData(100f, null, 100f)]
    [InlineData(100f, 70f, 64f)] // hidden: 6 short of what hides it
    [InlineData(100f, 2f, 0f)]
    [InlineData(1f, null, 0f)]
    public void GroundPoint_LandsShortOfWhatHidesIt(float distance, float? wall, float travelled)
    {
        FakePhysics physics = new() { HitDistance = wall };

        Vector2 point = AimLanding.GroundPoint(physics, new Vector2(10f, 20f), new Vector2(0f, 3f), distance);

        point.Should().Be(new Vector2(10f, 20f + travelled));
        if (distance > 1f)
        {
            physics.SightLength.Should().Be(100f);
        }
    }

    [Fact]
    public void DashAndGroundPoint_NoDirection_StaysWhereItStarts()
    {
        FakePhysics physics = new();

        AimLanding.Dash(physics, new Vector2(10f, 20f), Vector2.Zero, 100f, 9U).Should().Be(new Vector2(10f, 20f));
        AimLanding.GroundPoint(physics, new Vector2(10f, 20f), Vector2.Zero, 100f).Should().Be(new Vector2(10f, 20f));
    }

    private sealed class FakePhysics : IWorldPhysics2D
    {
        public float GetMoveSpeedMultiplier(Vector2 worldPosition) => 1f;

        public bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            return false;
        }

        public float? HitDistance { get; set; }

        public float SightLength { get; private set; }

        public (float Length, uint Mask) WayRay { get; private set; }

        public bool RaycastSight(in Ray2D ray, out RaycastHit2D hit)
        {
            this.SightLength = ray.MaxDistance;
            hit = new RaycastHit2D(true, this.HitDistance ?? 0f, default, default);
            return this.HitDistance.HasValue;
        }

        public bool RaycastWay(in Ray2D ray, uint terrainMask, out RaycastHit2D hit)
        {
            this.WayRay = (ray.MaxDistance, terrainMask);
            return this.RaycastSight(in ray, out hit);
        }
    }
}
