// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>The one rule for the light a hero carries, which the client draws and the server judges by (ADR-231 D4).</summary>
public sealed class CarriedLightTests
{
    [Fact]
    public void Of_TwoLights_GivesTheWiderWhereverItIsCarried()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        ItemArchetype[] lights = [.. rules.Items.All.ToArray().Where(i => i.Light.EmitsLight).OrderBy(i => i.Light.Radius)];
        (uint narrow, uint wide) = (lights[0].Id, lights[^1].Id);
        lights[^1].Light.Radius.Should().BeGreaterThan(lights[0].Light.Radius);

        CarriedLight.Of(rules.Items, narrow, wide, 0).Should().Be(lights[^1].Light);
        CarriedLight.Of(rules.Items, wide, 0, narrow).Should().Be(lights[^1].Light);
        CarriedLight.Of(rules.Items, 0, 0, narrow).Should().Be(lights[0].Light);
        CarriedLight.Of(rules.Items, 0, 0, 0).Should().Be(ItemLightSpec.None);
    }
}
