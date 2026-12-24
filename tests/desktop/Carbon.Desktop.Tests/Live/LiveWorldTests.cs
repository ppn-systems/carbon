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
    public async Task UntilAsync_AConditionThatNeverHolds_FailsAfterTenSeconds()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            Stopwatch clock = Stopwatch.StartNew();

            Func<Task> wait = () => live.UntilAsync(static () => false, "nothing");

            await wait.Should().ThrowAsync<XunitException>().WithMessage("*nothing*").ConfigureAwait(true);
            clock.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(10)).And.BeLessThan(TimeSpan.FromSeconds(15));
        }
    }
}
