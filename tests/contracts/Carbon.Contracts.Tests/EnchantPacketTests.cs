// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Reflection;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Serialization;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of enchanting (ADR-052).</summary>
public sealed class EnchantPacketTests
{
    [Fact]
    public void WireProtocol_Version_IsAtLeastOne() => Assert.True(WireProtocol.Version >= 1); // ADR-073: v1 baseline

    [Fact]
    public void ArmorFxBytes_AllEight_RoundTripOnSpawnAndEquipment()
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = 5,
            HeadUpgradeLevel = 1,
            ChestUpgradeLevel = 4,
            LegsUpgradeLevel = 7,
            FeetUpgradeLevel = 10,
            HeadEnchantGlow = 0x11,
            ChestEnchantGlow = 0x23,
            LegsEnchantGlow = 0x32,
            FeetEnchantGlow = 0x44,
        };
        using EntityEnteredViewEvent spawnCopy = EntityEnteredViewEvent.Deserialize(spawn.Serialize());
        Assert.Equal(new byte[] { 1, 4, 7, 10 }, new[] { spawnCopy.HeadUpgradeLevel, spawnCopy.ChestUpgradeLevel, spawnCopy.LegsUpgradeLevel, spawnCopy.FeetUpgradeLevel });
        Assert.Equal(new byte[] { 0x11, 0x23, 0x32, 0x44 }, new[] { spawnCopy.HeadEnchantGlow, spawnCopy.ChestEnchantGlow, spawnCopy.LegsEnchantGlow, spawnCopy.FeetEnchantGlow });

        using EntityEquipmentChangedEvent equipment = new()
        {
            NetworkId = 5,
            HeadUpgradeLevel = 2,
            ChestUpgradeLevel = 5,
            LegsUpgradeLevel = 8,
            FeetUpgradeLevel = 9,
            HeadEnchantGlow = 0x21,
            ChestEnchantGlow = 0x13,
            LegsEnchantGlow = 0x42,
            FeetEnchantGlow = 0x34,
        };
        using EntityEquipmentChangedEvent equipmentCopy = EntityEquipmentChangedEvent.Deserialize(equipment.Serialize());
        Assert.Equal(new byte[] { 2, 5, 8, 9 }, new[] { equipmentCopy.HeadUpgradeLevel, equipmentCopy.ChestUpgradeLevel, equipmentCopy.LegsUpgradeLevel, equipmentCopy.FeetUpgradeLevel });
        Assert.Equal(new byte[] { 0x21, 0x13, 0x42, 0x34 }, new[] { equipmentCopy.HeadEnchantGlow, equipmentCopy.ChestEnchantGlow, equipmentCopy.LegsEnchantGlow, equipmentCopy.FeetEnchantGlow });
    }

    [Fact]
    public void EnchantItemRequest_CarriesNoPriceOrOutcome_AndRoundTrips()
    {
        // The client names the item, the action, the scroll and the line; the server prices and rolls.
        string[] fields = [.. typeof(EnchantItemRequest)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(static p => p.GetCustomAttribute<SerializeOrderAttribute>() is not null)
            .OrderBy(static p => p.GetCustomAttribute<SerializeOrderAttribute>()!.Order)
            .Select(static p => p.Name)];
        Assert.Equal(["SlotIndex", "ExpectedItemId", "Action", "ScrollItemId", "LineIndex"], fields);

        using EnchantItemRequest request = new() { SlotIndex = 36, ExpectedItemId = 17, Action = EnchantAction.Reroll, ScrollItemId = 252, LineIndex = 2 };
        using EnchantItemRequest copy = EnchantItemRequest.Deserialize(request.Serialize());
        Assert.Equal((ushort)36, copy.SlotIndex);
        Assert.Equal((ushort)17, copy.ExpectedItemId);
        Assert.Equal(EnchantAction.Reroll, copy.Action);
        Assert.Equal((ushort)252, copy.ScrollItemId);
        Assert.Equal((byte)2, copy.LineIndex);
    }

    [Fact]
    public void EnchantResultAndSlotPackets_RoundTrip_KeepTheEnchantFields()
    {
        using EnchantItemReply result = new() { Status = OpStatus.Ok, Error = EnchantError.None, SlotIndex = 4, Action = EnchantAction.Enchant, LineIndex = 1, EnchantId = 9, Rank = 3 };
        using EnchantItemReply resultCopy = EnchantItemReply.Deserialize(result.Serialize());
        Assert.Equal((byte)9, resultCopy.EnchantId);
        Assert.Equal((byte)3, resultCopy.Rank);
        Assert.Equal((byte)1, resultCopy.LineIndex);

        using InventorySlotChangedEvent changed = new()
        {
            Slot = new() { SlotIndex = 4, Stack = new() { ItemId = 3, Quantity = 1, EnchantLines = 0x0503_0201UL, EnchantCount = 2 } },
        };
        using InventorySlotChangedEvent changedCopy = InventorySlotChangedEvent.Deserialize(changed.Serialize());
        Assert.Equal(0x0503_0201UL, changedCopy.Slot.Stack.EnchantLines);
        Assert.Equal((byte)2, changedCopy.Slot.Stack.EnchantCount);

        using EntityEquipmentChangedEvent equipment = new() { NetworkId = 7, EquippedWeaponId = 3, WeaponEnchantLines = 3 };
        using EntityEquipmentChangedEvent equipmentCopy = EntityEquipmentChangedEvent.Deserialize(equipment.Serialize());
        Assert.Equal((byte)3, equipmentCopy.WeaponEnchantLines);
    }

    [Theory]
    [InlineData((byte)0)] // not enchanted
    [InlineData((byte)3)] // an ADR-052 bare line count
    [InlineData((byte)0x14)] // ADR-054: 4 lines, offense
    [InlineData((byte)0x43)] // ADR-054: 3 lines, mixed
    [InlineData((byte)0x7F)] // every bit ADR-054 may set
    public void WeaponEnchantLines_PackedGlowByte_RoundTripsUnchangedOnSpawnAndEquipment(byte packed)
    {
        // ADR-054 D2: the field stays one byte at the same order, so every packed glow value travels as is.
        using EntityEnteredViewEvent spawn = new() { NetworkId = 9, WeaponEnchantLines = packed };
        using EntityEnteredViewEvent spawnCopy = EntityEnteredViewEvent.Deserialize(spawn.Serialize());
        Assert.Equal(packed, spawnCopy.WeaponEnchantLines);

        using EntityEquipmentChangedEvent equipment = new() { NetworkId = 9, WeaponEnchantLines = packed };
        using EntityEquipmentChangedEvent equipmentCopy = EntityEquipmentChangedEvent.Deserialize(equipment.Serialize());
        Assert.Equal(packed, equipmentCopy.WeaponEnchantLines);
    }

    [Fact]
    public void EnchantEnums_WireValues_AreStable()
    {
        Assert.Equal(0, (byte)EnchantAction.Enchant);
        Assert.Equal(1, (byte)EnchantAction.Cleanse);
        Assert.Equal(2, (byte)EnchantAction.Reroll);
        Assert.Equal(10, (byte)EnchantError.NoSuchLine);
    }
}
