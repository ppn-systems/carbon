// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Desktop.Diagnostics;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class FrameStatsSamplerTests
{
    [Fact]
    public void EndFrame_AFullWindow_LogsTheDrawsAndVerticesOfAFrame()
    {
        long draws = 0;
        long vertices = 0;
        using StringWriter log = new();
        FrameStatsSampler sampler = new(() => draws, () => vertices, log, window: 2);

        Frame(sampler, ref draws, ref vertices, 3, 300);
        log.ToString().Should().BeEmpty("the window is not full yet");
        Frame(sampler, ref draws, ref vertices, 5, 900);

        log.ToString().Should()
            .Contain("[FrameStats] scene=World frames=2 ")
            .And.Contain(" draws_per_frame avg=4.0 max=5 ")
            .And.Contain(" vertices_per_frame avg=600 max=900 ");
    }

    [Fact]
    public void EndFrame_AnotherScene_StartsTheWindowAgain()
    {
        long draws = 0;
        long vertices = 0;
        using StringWriter log = new();
        FrameStatsSampler sampler = new(() => draws, () => vertices, log, window: 2);
        sampler.BeginFrame();
        vertices += 1_000_000;
        sampler.EndFrame("Loading");

        Frame(sampler, ref draws, ref vertices, 1, 10);
        Frame(sampler, ref draws, ref vertices, 1, 10);

        log.ToString().Should().Contain(" vertices_per_frame avg=10 max=10 ").And.NotContain("Loading");
    }

    private static void Frame(FrameStatsSampler sampler, ref long draws, ref long vertices, int frameDraws, int frameVertices)
    {
        sampler.BeginFrame();
        draws += frameDraws;
        vertices += frameVertices;
        sampler.EndFrame("World");
    }
}
