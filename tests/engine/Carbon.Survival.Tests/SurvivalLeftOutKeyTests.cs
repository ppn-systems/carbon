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

    [Theory]
    [InlineData("restingRegenMultiplier", "restingRegenMultiplier", 1)]
    [InlineData("fatigueRegenScale.tired", "fatigueRegenScale.tired", 1)]
    [InlineData("hungerRegenScale.hungry", "hungerRegenScale.hungry", 1)]
    public void Stamina_KeyLeftOut_KeepsTheDeclaredDefault(string removed, string path, double expected)
    {
        ArgumentNullException.ThrowIfNull(path);
        StaminaConfig config = StaminaConfig.LoadFromJson(LeftOutKey.Without(Stamina, removed));

        Number(LeftOutKey.At(config, path)).Should().Be(expected);
    }

    [Theory]
    [InlineData("fatigueRegenScale", "tired", 1)]
    [InlineData("fatigueRegenScale", "veryTired", 1)]
    [InlineData("fatigueRegenScale", "exhausted", 1)]
    [InlineData("hungerRegenScale", "hungry", 1)]
    [InlineData("hungerRegenScale", "urgentlyHungry", 1)]
    [InlineData("hungerRegenScale", "starving", 1)]
    [InlineData("swingCosts", "bareHand", 0)]
    [InlineData("swingCosts", "spell", 0)]
    public void Stamina_EveryKeyOfASectionLeftOut_KeepsTheDeclaredDefaults(string section, string key, double expected)
    {
        StaminaConfig config = StaminaConfig.LoadFromJson(LeftOutKey.Emptied(Stamina, section));

        Number(LeftOutKey.At(config, $"{section}.{key}")).Should().Be(expected);
    }

    // The declared default of 1 is above the shipped band before it, so the ordering rule answers, with the default.
    [Theory]
    [InlineData("fatigueRegenScale.veryTired")]
    [InlineData("fatigueRegenScale.exhausted")]
    [InlineData("hungerRegenScale.urgentlyHungry")]
    [InlineData("hungerRegenScale.starving")]
    public void Stamina_LaterBandLeftOut_IsRefusedWithTheDeclaredDefault(string path)
    {
        Action load = () => StaminaConfig.LoadFromJson(LeftOutKey.Without(Stamina, path));

        load.Should().Throw<InvalidDataException>().WithMessage($"stamina.json '{path}' = 1 is outside*");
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
