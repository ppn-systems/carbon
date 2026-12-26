// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>ADR-170 D4: an entry of <c>items.json</c> that leaves a key out keeps the declared default.</summary>
public sealed class ItemLeftOutKeyTests
{
    [Fact]
    public void LoadFromJson_StatusKeysLeftOut_KeepTheDeclaredDefaults()
    {
        ItemCatalog catalog = ItemCatalog.LoadFromJson(
            """{ "version": 1, "items": [ { "id": 1, "code": "tonic", "name": "Tonic", "category": "consumable", "maxStack": 5, "grantsStatusEffect": "poisoned" } ] }""");

        catalog.TryGetByCode("tonic", out ItemCatalogEntry? entry).Should().BeTrue();
        ItemArchetype tonic = ItemCatalog.ToArchetype(entry!);

        tonic.GrantsStatusLevel.Should().Be(1);
        tonic.CleansesStatusEffects.Should().BeEmpty();
    }
}
