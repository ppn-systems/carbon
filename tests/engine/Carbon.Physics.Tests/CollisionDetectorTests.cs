// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Contacts;
using Carbon.Physics.Narrowphase;
using Carbon.Physics.Shapes;
using FluentAssertions;
using Xunit;

namespace Carbon.Physics.Tests;

public sealed class CollisionDetectorTests
{
    [Fact]
    public void TestCircleCircle_Overlap_CalculatesNormalAndDepth()
    {
        Circle2D a = new(new Vector2(0f, 0f), 10f);
        Circle2D b = new(new Vector2(15f, 0f), 10f);

        bool hit = CollisionDetector.TestCircleCircle(a, b, out CollisionContact contact);

        hit.Should().BeTrue();
        contact.HasCollision.Should().BeTrue();
        contact.Normal.X.Should().BeApproximately(1f, 0.001f);
        contact.Normal.Y.Should().Be(0f);
        contact.PenetrationDepth.Should().BeApproximately(5f, 0.001f);
    }
}
