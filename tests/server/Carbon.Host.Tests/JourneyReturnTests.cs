// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Up by any way and down by the balloon: one comes back where one began (ADR-187 D7).</summary>
public sealed class JourneyReturnTests
{
    [Fact]
    public async Task UpByAWaystone_DownByTheBalloon_LandsBesideThatWaystone()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (int X, int Y) stone = worlds.RaiseWaystone(40, 0);
        await worlds.BalloonUpAsync().ConfigureAwait(true);
        await worlds.BalloonDownAsync().ConfigureAwait(true);

        await worlds.WaystoneUpAsync(stone).ConfigureAwait(true);
        await worlds.BalloonDownAsync().ConfigureAwait(true);

        worlds.World.WorldId.Should().Be("overworld");
        worlds.TilesFrom(stone).Should().BeLessThanOrEqualTo(3);
    }
}
