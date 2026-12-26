// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Shapes;
using FluentAssertions;
using Xunit;

namespace Carbon.Physics.Tests;

public sealed class Aabb2DTests
{
    [Fact]
    public void FromCenterSize_ShouldCalculateMinAndMaxCorrectly()
    {
        Aabb2D box = Aabb2D.FromCenterSize(new Vector2(100f, 100f), new Vector2(40f, 20f));

        box.Min.Should().Be(new Vector2(80f, 90f));
        box.Max.Should().Be(new Vector2(120f, 110f));
        box.Center.Should().Be(new Vector2(100f, 100f));
    }

}
