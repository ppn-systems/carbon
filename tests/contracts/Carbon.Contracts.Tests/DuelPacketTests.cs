// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.C2S;
using Carbon.Contracts.Entities.Duels.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of consensual duels (ADR-084).</summary>
public sealed class DuelPacketTests
{
    [Fact]
    public void TheProtocolVersion_Stays() => Assert.Equal(1, WireProtocol.Version);

    [Fact]
    public void Verbs_AboutAnotherPlayer_CarryThatPlayer()
    {
        using InviteToDuel invite = new() { TargetNetworkId = 97UL };
        using InviteToDuel inviteCopy = InviteToDuel.Deserialize(invite.Serialize());
        using AcceptDuel accept = new() { TargetNetworkId = 98UL };
        using AcceptDuel acceptCopy = AcceptDuel.Deserialize(accept.Serialize());
        using DeclineDuel decline = new() { TargetNetworkId = 99UL };
        using DeclineDuel declineCopy = DeclineDuel.Deserialize(decline.Serialize());

        Assert.Equal((97UL, 98UL, 99UL), (inviteCopy.TargetNetworkId, acceptCopy.TargetNetworkId, declineCopy.TargetNetworkId));
    }

    [Fact]
    public void Status_RoundTrips()
    {
        using DuelChangedEvent status = new()
        {
            Phase = DuelPhase.Ended,
            Result = DuelResult.Victory,
            Incoming = true,
            OpponentNetworkId = 7UL,
            CenterX = 12.5f,
            CenterY = -3f,
            Radius = 384f,
            TimeLeftMs = 179_000U,
            ReturnMs = 4_200U,
        };
        using DuelChangedEvent copy = DuelChangedEvent.Deserialize(status.Serialize());

        Assert.Equal(DuelPhase.Ended, copy.Phase);
        Assert.Equal(DuelResult.Victory, copy.Result);
        Assert.True(copy.Incoming);
        Assert.Equal(7UL, copy.OpponentNetworkId);
        Assert.Equal(12.5f, copy.CenterX);
        Assert.Equal(-3f, copy.CenterY);
        Assert.Equal(384f, copy.Radius);
        Assert.Equal(179_000U, copy.TimeLeftMs);
        Assert.Equal(4_200U, copy.ReturnMs);
    }
}
