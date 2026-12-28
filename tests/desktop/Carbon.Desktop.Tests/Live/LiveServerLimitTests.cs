// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Nalix.Environment.Configuration;
using Nalix.Runtime.Options;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

[Collection(LiveHostGroup.Name)]
public sealed class LiveServerLimitTests
{
    [Fact]
    public async Task Start_WhereThePackagesLimitsStand_PutsTheHostsInForce()
    {
        Action restore = RequestLimits.Apply(new TokenBucketOptions());
        try
        {
            LiveWorld world = await LiveWorld.StartAsync().ConfigureAwait(true);
            await using ConfiguredAsyncDisposable scope = world.ConfigureAwait(true);

            TokenBucketOptions limits = ConfigurationManager.Instance.Get<TokenBucketOptions>();

            limits.Partition.Should().Be(RateLimitPartition.Connection, "one player's burst must not lock out the address");
            limits.CapacityTokens.Should().Be(150);
        }
        finally
        {
            restore();
        }
    }
}
