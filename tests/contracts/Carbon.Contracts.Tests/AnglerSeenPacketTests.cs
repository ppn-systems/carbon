// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contract of what others see of a cast (ADR-153).</summary>
public sealed class AnglerSeenPacketTests
{
    [Fact]
    public void AnglerSeenEvent_RoundTrips()
    {
        using AnglerSeenEvent sent = new() { NetworkId = ulong.MaxValue - 1UL, Cast = SeenCast.CalledOff, TileX = int.MinValue, TileY = int.MaxValue, ItemId = ushort.MaxValue };
        using AnglerSeenEvent copy = AnglerSeenEvent.Deserialize(sent.Serialize());

        Assert.Equal(sent.NetworkId, copy.NetworkId);
        Assert.Equal(SeenCast.CalledOff, copy.Cast);
        Assert.Equal(int.MinValue, copy.TileX);
        Assert.Equal(int.MaxValue, copy.TileY);
        Assert.Equal(ushort.MaxValue, copy.ItemId);
    }
}
