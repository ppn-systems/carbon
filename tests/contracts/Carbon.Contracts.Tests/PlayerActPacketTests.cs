// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contract of a player's act (ADR-135).</summary>
public sealed class PlayerActPacketTests
{
    [Fact]
    public void Acted_RoundTrips()
    {
        using PlayerActedEvent sent = new() { NetworkId = ulong.MaxValue - 1UL, Act = PlayerAct.Kneel, ItemId = ushort.MaxValue, AimX = -12.5f, AimY = 4_096f };
        using PlayerActedEvent copy = PlayerActedEvent.Deserialize(sent.Serialize());

        Assert.Equal(sent.NetworkId, copy.NetworkId);
        Assert.Equal(PlayerAct.Kneel, copy.Act);
        Assert.Equal(ushort.MaxValue, copy.ItemId);
        Assert.Equal(-12.5f, copy.AimX);
        Assert.Equal(4_096f, copy.AimY);
    }

    [Fact]
    public void EveryAct_HasALength()
    {
        foreach (PlayerAct act in Enum.GetValues<PlayerAct>())
        {
            Assert.Equal(act == PlayerAct.None, PlayerActDurations.Seconds(act) == 0f);
        }
    }
}
