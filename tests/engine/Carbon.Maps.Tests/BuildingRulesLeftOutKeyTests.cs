// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-170 D4: a building rule left out of <c>structures.json</c> keeps the declared default.</summary>
public sealed class BuildingRulesLeftOutKeyTests
{
    [Theory]
    [InlineData("deconstructRefundFraction", 0.75)]
    [InlineData("destroyedDropFraction", 0.25)]
    [InlineData("deconstructWorkFraction", 0.5)]
    [InlineData("builderReachTiles", 3)]
    [InlineData("placementReachTiles", 4)]
    [InlineData("builderWorkPerSecond", 60)]
    public void Parse_RuleLeftOut_KeepsTheDeclaredDefault(string key, double expected)
    {
        ArgumentNullException.ThrowIfNull(key);
        BuildingRules rules = StructureCatalog.Parse(LeftOutKey.Without("structures.json", key)).Rules;

        Convert.ToDouble(LeftOutKey.At(rules, key), CultureInfo.InvariantCulture).Should().Be(expected);
    }
}
