// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

public sealed class MeasurementTests
{
    [Fact]
    public void Measure_ReadingsBeforeTheWarmUpEnds_AreLeftOut()
    {
        // 10 MB while starting, 100 MB just after the warm-up, 150 MB at the end.
        List<MemorySample> samples = [.. Enumerable.Range(0, 161).Select(second =>
            new MemorySample(second, second < 60 ? 10L : second < 120 ? 100L : 150L))];

        MemoryGrowth.Measure(samples, warmupSeconds: 60d, endSeconds: 160d).Should().Be(new MemoryGrowth(100L, 150L));
    }

    [Fact]
    public void Measure_OneHighReading_DoesNotDecideTheRun()
    {
        List<MemorySample> samples = [.. Enumerable.Range(0, 101).Select(second => new MemorySample(second, second == 100 ? 900L : 100L))];

        MemoryGrowth.Measure(samples, warmupSeconds: 0d, endSeconds: 100d)!.Value.IsOverLimit.Should().BeFalse();
    }

    [Fact]
    public void Measure_NoReadingAfterTheWarmUp_IsNothing() =>
        MemoryGrowth.Measure([new MemorySample(1d, 100L)], warmupSeconds: 60d, endSeconds: 120d).Should().BeNull();

    [Fact]
    public void From_Ticks_ReportsTheNearestRankPercentilesAndOverruns()
    {
        double[] milliseconds = [.. Enumerable.Range(1, 200).Select(i => (double)i).Reverse()];

        TickTimes ticks = TickTimes.From(milliseconds, intervalMilliseconds: 195d, elapsedSeconds: 10d);

        ticks.Should().Be(new TickTimes(200, 100d, 198d, 200d, 5, 20d));
    }

    [Fact]
    public void TryParse_TheLineTheHostWrites_ReadsBackEveryFigure()
    {
        HostReport written = new(new TickTimes(900, 1.5, 6.25, 23.5, 2, 29.9), 123_456_789L, 9_876L, 52);

        HostReport.TryParse(written.Format(), out HostReport read).Should().BeTrue();

        read.Should().Be(written);
    }
}
