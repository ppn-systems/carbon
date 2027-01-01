// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Xunit.Sdk;

namespace Carbon.Desktop.Tests.Live;

/// <summary>The harness the scenarios wait with.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class LiveWorldTests
{
    [Fact]
    public async Task UntilAsync_AConditionThatNeverHolds_FailsAfterTheWorldsLimit()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            // Ten seconds, of the three minutes the CI step has; the test itself waits out a shorter one.
            live.Limit.Should().Be(TimeSpan.FromSeconds(10));
            live.Limit = TimeSpan.FromSeconds(1);
            Stopwatch clock = Stopwatch.StartNew();

            Func<Task> wait = () => live.UntilAsync(static () => false, "nothing");

            await wait.Should().ThrowAsync<XunitException>().WithMessage("*nothing*").ConfigureAwait(true);
            clock.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1)).And.BeLessThan(TimeSpan.FromSeconds(6));
        }
    }
}
