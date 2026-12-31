// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Diagnostics;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>When the debug panel takes its facts again, and what one frame drew.</summary>
public sealed class DebugSamplerTests
{
    private const double Frame = 1d / 64d;

    [Fact]
    public void TryTake_EveryFrameForASecond_IsDueFourTimes()
    {
        DebugSampler sampler = new();
        int taken = 0;

        for (int i = 0; i < 64; i++)
        {
            sampler.Time(Frame);
            taken += sampler.TryTake(Frame, 0L, 0L, inWorld: true, GraphicsQuality.High, out _) ? 1 : 0;
            sampler.Drawn(0L, 0L);
        }

        _ = taken.Should().Be(4);
    }

    [Fact]
    public void TryTake_CountersRunningOn_CountsOneFrameWithoutThePanel()
    {
        DebugSampler sampler = new();
        _ = sampler.TryTake(0.25, 500L, 9_000L, inWorld: false, GraphicsQuality.Low, out DebugSample first);
        sampler.Drawn(510L, 9_100L);

        _ = sampler.TryTake(0.25, 730L, 58_000L, inWorld: true, GraphicsQuality.High, out DebugSample second);

        _ = first.DrawCalls.Should().Be(0L, "nothing was counted before the first panel");
        _ = second.Should().Be(new DebugSample(0, 0, 220L, 48_900L, true, GraphicsQuality.High));
    }

    [Fact]
    public void Forget_AfterThePanelWasHidden_IsDueAtOnceAndCountsNothingOld()
    {
        DebugSampler sampler = new();
        _ = sampler.TryTake(Frame, 10L, 100L, inWorld: true, GraphicsQuality.High, out _);
        sampler.Drawn(20L, 200L);

        sampler.Forget();
        bool due = sampler.TryTake(Frame, 9_000L, 90_000L, inWorld: true, GraphicsQuality.High, out DebugSample sample);

        _ = due.Should().BeTrue();
        _ = sample.DrawCalls.Should().Be(0L);
    }

    [Fact]
    public void Time_ASecondOfFrames_PutsThePaceInTheSample()
    {
        DebugSampler sampler = new();
        for (int i = 0; i < 49; i++)
        {
            sampler.Time(0.02);
        }

        sampler.Time(0.05);
        _ = sampler.TryTake(0.05, 0L, 0L, inWorld: true, GraphicsQuality.High, out DebugSample sample);

        _ = (sample.Fps, sample.WorstFrameMs).Should().Be((49, 50));
    }
}
