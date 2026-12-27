// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>ADR-019: the loot members appended to <see cref="EntityEnteredViewEvent"/> survive the wire.</summary>
public sealed class EntitySpawnLootContractTests
{
    [Fact]
    public void EntityEnteredViewEvent_RoundTrip_PreservesCurrencyOwnerAndProtection()
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = 5_001UL,
            Kind = EntityKind.LootDrop,
            Name = "Gold",
            LootCount = 37,
            WeaponUpgradeLevel = 0,
            LootCurrency = LootCurrency.Gold,
            LootOwnerNetworkId = 900UL,
            LootProtectionMs = 59_967U,
        };

        using EntityEnteredViewEvent copy = EntityEnteredViewEvent.Deserialize(spawn.Serialize());

        Assert.Equal(EntityKind.LootDrop, copy.Kind);
        Assert.Equal(37, copy.LootCount);
        Assert.Equal(LootCurrency.Gold, copy.LootCurrency);
        Assert.Equal(900UL, copy.LootOwnerNetworkId);
        Assert.Equal(59_967U, copy.LootProtectionMs);
    }
}
