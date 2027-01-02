// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Atmospherics;
using Carbon.Combat.Statuses.Config;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The carried light while the one that follows makes it sink (ADR-231 D4).</summary>
public sealed class SinkingLightTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Resolve_WhileTheLightSinks_ItIsSmallAndComesBack(bool steady)
    {
        StillWorld inventory = new();
        float full = PlayerLightResolver.Resolve(inventory, inventory, underground: true, steady).Radius;

        float middle = PlayerLightResolver.Resolve(inventory, Sinking(2f), underground: true, steady).Radius;
        float last = PlayerLightResolver.Resolve(inventory, Sinking(0.01f), underground: true, steady).Radius;

        middle.Should().BeLessThan(full * 0.6f);
        last.Should().BeApproximately(full, full * 0.02f);
    }

    [Fact]
    public void Resolve_ForOneWhoAskedForFewerFlashes_TheLightSinksAsAnEvenFade()
    {
        StillWorld inventory = new();
        float previous = PlayerLightResolver.Resolve(inventory, Sinking(3.99f), underground: true, steady: true).Radius;

        for (float left = 3.9f; left > 2f; left -= 0.1f)
        {
            float radius = PlayerLightResolver.Resolve(inventory, Sinking(left), underground: true, steady: true).Radius;
            radius.Should().BeLessThanOrEqualTo(previous);
            previous = radius;
        }
    }

    private static IWorldCombatView Sinking(float secondsLeft)
    {
        StatusEffectCatalog catalog = StatusEffectLoader.ShippedDefaults();
        catalog.TryGetByKey("sinking_light", out StatusEffectDefinition definition).Should().BeTrue();
        IWorldCombatView combat = Substitute.For<IWorldCombatView>();
        combat.StatusEffectDefinitions.Returns(catalog);
        combat.LocalStatusEffects.Returns(new List<LocalStatusEffect> { new(definition.Id, 1, secondsLeft, 4f, 1f, 0, 0) });
        return combat;
    }
}
