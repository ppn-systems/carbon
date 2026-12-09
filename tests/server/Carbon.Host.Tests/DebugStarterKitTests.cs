// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Items.Enhancement;

namespace Carbon.Host.Tests;

/// <summary>Characterization of the Debug-host starter kits applied at character creation (worn gear, forged armour).</summary>
public sealed class DebugStarterKitTests
{
    [Fact]
    public async Task CreateCharacterAsync_ForgeKitWithWornGear_StartsTheSwordAtFortyPercent()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        using AuthService auth = NewAuth(new DebugStarterKit { ForgeKit = true, WornGear = true });

        ItemSlot sword = await CreateAndReadSlotAsync(auth, 2).ConfigureAwait(true);
        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, rules.Items.TryGet(sword.ItemId, out ItemArchetype? def) ? def : null!, 8);

        sword.UpgradeLevel.Should().Be(8);
        sword.Durability.Should().BeApproximately(max * 0.4f, 0.01f, "worn gear starts at 40 % durability");
    }

    [Fact]
    public async Task CreateCharacterAsync_ForgeKitWithWornGearPercents_UsesThePercentsInSlotOrder()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        using AuthService auth = NewAuth(new DebugStarterKit { ForgeKit = true, WornGearPercents = [25, 90] });

        ItemSlot sword = await CreateAndReadSlotAsync(auth, 2).ConfigureAwait(true);
        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, rules.Items.TryGet(sword.ItemId, out ItemArchetype? def) ? def : null!, 8);

        sword.Durability.Should().BeApproximately(max * 0.25f, 0.01f, "the only durable item takes the first percent");
    }

    [Fact]
    public async Task CreateCharacterAsync_ArmorFx_WearsForgedIronArmourWithDefenseLines()
    {
        using AuthService auth = NewAuth(new DebugStarterKit { ArmorFxLevel = 3, ArmorFxLines = 2 });

        ItemSlot helmet = await CreateAndReadSlotAsync(auth, PlayerInventoryLayout.HeadSlot).ConfigureAwait(true);
        ItemSlot boots = await CreateAndReadSlotAsync(auth, PlayerInventoryLayout.FeetSlot).ConfigureAwait(true);

        helmet.ItemId.Should().Be(StarterGameCatalog.IronHelmet);
        helmet.UpgradeLevel.Should().Be(3);
        helmet.Enchantments.Count.Should().Be(2, "two defense lines were asked for");
        boots.ItemId.Should().Be(StarterGameCatalog.IronBoots);
    }

    [Fact]
    public async Task CreateCharacterAsync_NoKit_StartsEmptyWithNoGold()
    {
        using AuthService auth = NewAuth(DebugStarterKit.None);

        CharacterCreateOutcome created = await auth.CreateCharacterAsync(Guid.NewGuid(), "plain", TestLooks.Human, 0f, 0f).ConfigureAwait(true);

        created.Character!.Gold.Should().Be(0L);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(created.Character.InventoryBlob, bag).Should().BeTrue();
        for (int i = 0; i < bag.Capacity; i++)
        {
            bag.GetSlot(i).IsEmpty.Should().BeTrue("every character starts with nothing (ADR-030)");
        }
    }

    private static async Task<ItemSlot> CreateAndReadSlotAsync(AuthService auth, int slot)
    {
        CharacterCreateOutcome created = await auth.CreateCharacterAsync(Guid.NewGuid(), "kit", TestLooks.Human, 0f, 0f).ConfigureAwait(true);
        created.Succeeded.Should().BeTrue();
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(created.Character!.InventoryBlob, bag).Should().BeTrue();
        return bag.GetSlot(slot);
    }

    private static AuthService NewAuth(DebugStarterKit kit)
    {
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        characters.ListByAccountAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<CharacterRecord>>([]));
        characters.TryCreateAsync(Arg.Any<CharacterRecord>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        return new AuthService(Substitute.For<IAccountStore>(), characters, Substitute.For<IPasswordHasher>())
        {
            DebugKit = kit,
        };
    }
}
