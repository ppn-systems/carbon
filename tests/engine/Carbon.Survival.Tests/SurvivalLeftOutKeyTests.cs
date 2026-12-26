// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Survival.Tests;

/// <summary>ADR-170 D4: a key left out of a survival document keeps the declared default, or is asked for by name.</summary>
public sealed class SurvivalLeftOutKeyTests
{
    private const string Stamina = "stamina.json";

    [Fact]
    public void Stamina_RestingRegenMultiplierLeftOut_KeepsTheDeclaredDefault() =>
        StaminaConfig.LoadFromJson(LeftOutKey.Without(Stamina, "restingRegenMultiplier")).RestingRegenMultiplier.Should().Be(1f);

    [Theory]
    [InlineData("bareHand")]
    [InlineData("melee")]
    [InlineData("tool")]
    [InlineData("ranged")]
    [InlineData("spell")]
    public void Stamina_SwingCostLeftOut_IsNothing(string key)
    {
        StaminaConfig config = StaminaConfig.LoadFromJson(LeftOutKey.Without(Stamina, "swingCosts." + key));

        Number(LeftOutKey.At(config, "swingCosts." + key)).Should().Be(0d);
    }

    [Theory]
    [InlineData("fatigueRegenScale.tired")]
    [InlineData("fatigueRegenScale.veryTired")]
    [InlineData("fatigueRegenScale.exhausted")]
    [InlineData("hungerRegenScale.hungry")]
    [InlineData("hungerRegenScale.urgentlyHungry")]
    [InlineData("hungerRegenScale.starving")]
    public void Stamina_BandLeftOut_IsRefusedByName(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        Action load = () => StaminaConfig.LoadFromJson(LeftOutKey.Without(Stamina, path));

        load.Should().Throw<InvalidDataException>().WithMessage($"stamina.json*required*'{path.Split('.')[^1]}'*");
    }

    [Theory]
    [InlineData("fatigueRegenScale")]
    [InlineData("hungerRegenScale")]
    [InlineData("swingCosts")]
    [InlineData("itemSwingCosts")]
    public void Stamina_RequiredKeyLeftOut_IsRefusedByName(string key)
    {
        Action load = () => StaminaConfig.LoadFromJson(LeftOutKey.Without(Stamina, key));

        load.Should().Throw<InvalidDataException>().WithMessage($"stamina.json*required*'{key}'*");
    }

    [Fact]
    public void Needs_OnlyTheRequiredKeys_GiveEveryDeclaredDefault()
    {
        NeedsConfig config = NeedsConfig.LoadFromJson("""{ "foodActivity": {}, "restActivity": {} }""");

        NeedsConfig declared = new() { FoodActivity = new(), RestActivity = new() };
        config.Should().BeEquivalentTo(declared);
    }

    [Theory]
    [InlineData("foodActivity")]
    [InlineData("restActivity")]
    public void Needs_RequiredKeyLeftOut_IsRefusedByName(string key)
    {
        Action load = () => NeedsConfig.LoadFromJson(LeftOutKey.Without("needs.json", key));

        load.Should().Throw<JsonException>().WithMessage($"*required*'{key}'*");
    }

    [Theory]
    [InlineData("0.spoilsInto", "*required*'spoilsInto'*")]
    public void Food_RequiredKeyLeftOut_IsRefusedByName(string path, string message)
    {
        Action load = () => FoodCatalog.LoadFromJson(LeftOutKey.Without("food.json", path), 100f);

        load.Should().Throw<JsonException>().WithMessage(message);
    }

    [Fact]
    public void Food_ItemIdLeftOut_IsRefusedAsMissing()
    {
        Action load = () => FoodCatalog.LoadFromJson(LeftOutKey.Without("food.json", "0.itemId"), 100f);

        load.Should().Throw<InvalidDataException>().WithMessage("food.json entry is missing itemId.");
    }

    private static double Number(object value) => Convert.ToDouble(value, CultureInfo.InvariantCulture);
}
