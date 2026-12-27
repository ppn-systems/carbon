// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Economy.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The bounty gold cap of <c>economy.json</c>.</summary>
public sealed class BountyConfigTests
{
    [Fact]
    public void LoadFromJson_BountyCapOfNothing_IsRejected()
    {
        string json = ShippedConfig.Read("economy.json");
        json.Should().Contain("\"goldPerStage\": 10", "the case must change the shipped document");

        Action load = () => EconomyConfig.LoadFromJson(json.Replace("\"goldPerStage\": 10", "\"goldPerStage\": 0", StringComparison.Ordinal));

        load.Should().Throw<InvalidDataException>().WithMessage("*goldPerStage*");
    }

    [Fact]
    public void LoadFromJson_MinTicketStageOfNothing_IsRejected()
    {
        string json = ShippedConfig.Read("economy.json");
        json.Should().Contain("\"minTicketStage\": 35", "the case must change the shipped document");

        Action load = () => EconomyConfig.LoadFromJson(json.Replace("\"minTicketStage\": 35", "\"minTicketStage\": 0", StringComparison.Ordinal));

        load.Should().Throw<InvalidDataException>().WithMessage("*minTicketStage*");
    }
}
