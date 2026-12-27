// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.C2S;
using Carbon.Contracts.Entities.Duels.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of consensual duels (ADR-084).</summary>
public sealed class DuelPacketTests
{
    [Fact]
    public void Opcodes_AreTheAssignedOnes_AndTheProtocolVersionStays()
    {
        Assert.Equal((ushort)0x120B, EntityOpCode.DuelCommand);
        Assert.Equal((ushort)0x123D, EntityOpCode.DuelStatus);
        Assert.Equal(1, WireProtocol.Version);
    }

    [Fact]
    public void Command_CarriesAnActionAndATarget_AndRoundTrips()
    {
        using DuelCommand command = new() { Action = DuelAction.Forfeit, TargetNetworkId = 99UL };
        using DuelCommand copy = DuelCommand.Deserialize(command.Serialize());

        Assert.Equal(DuelAction.Forfeit, copy.Action);
        Assert.Equal(99UL, copy.TargetNetworkId);
    }

    [Fact]
    public void Status_RoundTrips()
    {
        using DuelStatus status = new()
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
        using DuelStatus copy = DuelStatus.Deserialize(status.Serialize());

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
