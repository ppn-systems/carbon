// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Camera;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

public sealed class ScreenProjectionTests
{
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0f, 720f)]
    [InlineData(1280f, 0f)]
    [InlineData(-4f, -4f)]
    public void TopLeft_EmptyOrNegativeSize_IsFinite(float width, float height)
    {
        Matrix4x4 projection = ScreenProjection.TopLeft(width, height);

        IsFinite(projection).Should().BeTrue("a minimized window must not feed NaN/infinity uniforms to the shaders");
    }

    [Fact]
    public void TopLeft_RealSize_MatchesTheTopLeftOrthographicProjection()
    {
        Matrix4x4 projection = ScreenProjection.TopLeft(1280f, 720f);

        projection.Should().Be(Matrix4x4.CreateOrthographicOffCenter(0f, 1280f, 720f, 0f, -1f, 1f));
    }

    private static bool IsFinite(in Matrix4x4 m) =>
        float.IsFinite(m.M11) && float.IsFinite(m.M12) && float.IsFinite(m.M13) && float.IsFinite(m.M14) &&
        float.IsFinite(m.M21) && float.IsFinite(m.M22) && float.IsFinite(m.M23) && float.IsFinite(m.M24) &&
        float.IsFinite(m.M31) && float.IsFinite(m.M32) && float.IsFinite(m.M33) && float.IsFinite(m.M34) &&
        float.IsFinite(m.M41) && float.IsFinite(m.M42) && float.IsFinite(m.M43) && float.IsFinite(m.M44);
}
