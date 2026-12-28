// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Nodes;
using Carbon.Economy.WorldBoss;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The checks of what <c>world_boss.json</c> says of a boss called by a horn (ADR-201).</summary>
public sealed class WorldBossCallTableTests
{
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));

    [Theory]
    [InlineData("aloneHealthMultiplier", 0)]
    [InlineData("aloneHealthMultiplier", 3.1)]
    [InlineData("calledAnnounceSeconds", 0)]
    [InlineData("calledAnnounceSeconds", 601)]
    [InlineData("callHoldBackSeconds", -1)]
    [InlineData("callHoldBackSeconds", 7200)]
    public void CalledBossSetting_OutOfRange_IsRefused(string setting, double value)
    {
        JsonObject document = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config", "world_boss.json")))!.AsObject();
        document[setting] = value;

        Action load = () => WorldBossTable.LoadFromJson(document.ToJsonString(), s_economy.ItemRules.ItemCatalog);

        load.Should().Throw<Exception>().WithMessage($"*{setting}*");
    }
}
