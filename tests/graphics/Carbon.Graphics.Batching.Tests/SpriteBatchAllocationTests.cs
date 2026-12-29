// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Tests.Fakes;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

/// <summary>A pass of <see cref="SpriteBatch"/> leaves nothing behind for the collector, whatever order it draws in.</summary>
public sealed class SpriteBatchAllocationTests
{
    [Theory]
    [InlineData(DepthSortMode.Immediate)]
    [InlineData(DepthSortMode.YSorted)]
    public void End_AfterEitherSortMode_AllocatesNothingOnceWarm(DepthSortMode mode)
    {
        (FrameGl frame, _) = FrameGl.Create();
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch batch = new(device);
        using FakeTexture first = new(frame, 7, 8, 8);
        using FakeTexture second = new(frame, 9, 8, 8);

        AllocationResult passes = AllocationProbe.Measure(200, 50, _ =>
        {
            batch.Begin(mode);
            for (int i = 0; i < 16; i++)
            {
                batch.Draw(i % 3 == 0 ? second : first, new RectangleF(i, 16 - i, 1f, 1f));
            }

            batch.End();
        });

        passes.Bytes.Should().Be(0, passes.ToString());
    }
}
