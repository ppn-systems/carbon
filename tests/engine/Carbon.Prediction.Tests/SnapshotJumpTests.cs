// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Prediction.Remote;
using FluentAssertions;
using Xunit;

namespace Carbon.Prediction.Tests;

/// <summary>A figure that is set somewhere else must not be seen sliding there.</summary>
public sealed class SnapshotJumpTests
{
    private const double Tick = 1.0 / 30.0;

    [Fact]
    public void Sample_BossSetBackOnItsLeash_StandsUntilTheSecondSnapshotAndThenIsThere()
    {
        SnapshotInterpolationBuffer buffer = new();
        buffer.PushSnapshot(new TransformSnapshot(10.0, new Vector2(900f, 0f), new Vector2(150f, 0f)));
        buffer.PushSnapshot(new TransformSnapshot(10.0 + Tick, new Vector2(100f, 0f), Vector2.Zero));

        TransformSnapshot between = buffer.Sample(10.0 + (Tick / 2.0));
        TransformSnapshot arrived = buffer.Sample(10.0 + Tick);

        between.Position.Should().Be(new Vector2(900f, 0f));
        between.Velocity.Should().Be(Vector2.Zero, "the legs do not run while it is set elsewhere");
        arrived.Position.Should().Be(new Vector2(100f, 0f));
    }

    [Theory]
    [InlineData(300f)] // running
    [InlineData(387f)] // the fastest mount
    public void Sample_OneSecondOfPacketsLostWhileMoving_StillGlides(float speed)
    {
        SnapshotInterpolationBuffer buffer = new();
        buffer.PushSnapshot(new TransformSnapshot(5.0, Vector2.Zero, new Vector2(speed, 0f)));
        buffer.PushSnapshot(new TransformSnapshot(6.0, new Vector2(speed, 0f), new Vector2(speed, 0f)));

        TransformSnapshot middle = buffer.Sample(5.5);

        middle.Position.X.Should().BeApproximately(speed / 2f, 0.01f);
        middle.Velocity.X.Should().BeApproximately(speed, 0.01f);
    }
}
