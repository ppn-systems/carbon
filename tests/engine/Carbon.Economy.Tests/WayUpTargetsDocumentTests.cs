// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Nodes;
using Carbon.Economy.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary><c>economy.json → designTargets.wayUp</c> (ADR-186) is whole and possible, or the document is refused.</summary>
public sealed class WayUpTargetsDocumentTests
{
    [Theory]
    [InlineData("realmHours", "{}", "realmHours")]
    [InlineData("realmHours", "{ \"9\": 0 }", "realmHours")]
    [InlineData("realmHoursTolerance", "1", "realmHoursTolerance")]
    [InlineData("judgedStageHours", "0", "judgedStageHours")]
    [InlineData("stageOverNeighbours", "0.5", "stageOverNeighbours")]
    [InlineData("veinShare", "1.5", "veinShare")]
    [InlineData("kitOreHours", "0", "kitOreHours")]
    public void LoadFromJson_ImpossibleTarget_IsRefusedByName(string name, string value, string named)
    {
        Action load = () => EconomyConfig.LoadFromJson(Edited(wayUp => wayUp[name] = JsonNode.Parse(value)));

        load.Should().Throw<InvalidDataException>().WithMessage($"*designTargets.wayUp.{named}*");
    }

    [Theory]
    [InlineData("realmHours")]
    [InlineData("realmHoursTolerance")]
    [InlineData("judgedStageHours")]
    [InlineData("stageOverNeighbours")]
    [InlineData("veinShare")]
    [InlineData("kitOreHours")]
    public void LoadFromJson_MissingTarget_IsRefusedByName(string name)
    {
        Action load = () => EconomyConfig.LoadFromJson(Edited(wayUp => wayUp.Remove(name)));

        load.Should().Throw<Exception>().WithMessage($"*{name}*");
    }

    private static string Edited(Action<JsonObject> edit)
    {
        JsonNode document = JsonNode.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "economy.json")))!;
        edit(document["designTargets"]!["wayUp"]!.AsObject());
        return document.ToJsonString();
    }
}
