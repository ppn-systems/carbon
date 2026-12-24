// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Text;
using Carbon.Combat.Statuses.Config;
using Carbon.Configuration.Catalog;
using Carbon.Configuration;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Networking.Player;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the effects the server sent do to the predicted player, without a session around them.</summary>
public sealed class StatusEffectStateTests
{
    [Theory]
    [InlineData("stunned")]
    [InlineData("slimed")]
    public void MoveScale_StunOrRoot_StopsMovement(string key)
    {
        StatusEffectState state = Synced(out StatusEffectCatalog catalog);

        state.Effects = [Effect(catalog, "slowed"), Effect(catalog, key)];

        state.MoveScale().Should().Be(0f);
    }

    [Fact]
    public void MoveScale_Slow_TakesTheMultiplierOfItsLevel()
    {
        StatusEffectState state = Synced(out StatusEffectCatalog catalog);
        catalog.TryGetByKey("slowed", out StatusEffectDefinition slow).Should().BeTrue();

        state.Effects = [Effect(catalog, "slowed", level: 2)];

        state.MoveScale().Should().Be(slow.MoveSpeedMultiplierAt(2));
    }

    [Fact]
    public void IsUnsaddled_OnlyWithTheUnsaddledEffect()
    {
        StatusEffectState state = Synced(out StatusEffectCatalog catalog);
        state.Effects = [Effect(catalog, "slowed")];
        state.IsUnsaddled.Should().BeFalse();

        state.Effects = [Effect(catalog, "slowed"), Effect(catalog, "unsaddled")];

        state.IsUnsaddled.Should().BeTrue();
    }

    [Fact]
    public void Tick_CountsATimedEffectDownToZero()
    {
        StatusEffectState state = Synced(out StatusEffectCatalog catalog);
        state.Effects = [Effect(catalog, "slowed")];

        state.Tick(0.5f);
        state.Effects[0].RemainingSeconds.Should().Be(1.5f);

        state.Tick(5f);
        state.Effects[0].RemainingSeconds.Should().Be(0f);
    }

    private static StatusEffectState Synced(out StatusEffectCatalog catalog)
    {
        string json = File.ReadAllText(RepositoryPaths.ConfigFile("status_effects.json"));
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        StatusEffectState state = new();
        state.ApplyConfig(new ConfigCatalog(1, [new ConfigCatalogEntry(StatusEffectCatalog.DocumentName, ConfigContentHash.Compute(bytes), 1, bytes)]));
        catalog = StatusEffectCatalog.LoadFromJson(json);
        return state;
    }

    private static LocalStatusEffect Effect(StatusEffectCatalog catalog, string key, byte level = 1)
    {
        catalog.TryGetByKey(key, out StatusEffectDefinition definition).Should().BeTrue();
        return new LocalStatusEffect(definition.Id, 1, 2f, 2f, 0f, 0, 0, level);
    }
}
