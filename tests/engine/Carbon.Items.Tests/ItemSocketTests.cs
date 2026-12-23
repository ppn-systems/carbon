// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Serialization;
using Carbon.Items.Sockets;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>Sockets on inventory items (ADR-093 D6): the codec keeps gems, reads version 1 and socketed gear never stacks.</summary>
public sealed class ItemSocketTests
{
    private static readonly ItemSlot s_gear = new(
        405U, 1, 77UL, 12.5f, 4, 0f, new ItemEnchantments(0x0503_0201UL, 4));

    [Fact]
    public void InventoryCodec_KeepsGems()
    {
        InventoryContainer saved = new(PlayerInventoryLayout.TotalCapacity);
        ItemSlot socketed = s_gear with { Sockets = default(ItemSockets).With(0, new Gem(1)).With(1, new Gem(15)) };
        saved.SetSlot(5, in socketed);
        InventoryContainer loaded = new(PlayerInventoryLayout.TotalCapacity);

        InventoryBinaryCodec.TryDeserializeInto(InventoryBinaryCodec.Serialize(saved), loaded).Should().BeTrue();

        loaded.GetSlot(5).Should().Be(socketed);
    }

    [Fact]
    public void InventoryCodec_ReadsFormatVersion1Unchanged()
    {
        InventoryContainer saved = new(PlayerInventoryLayout.TotalCapacity);
        saved.SetSlot(5, in s_gear);

        // A version 1 entry is the version 2 one without its two trailing socket bytes.
        byte[] v1 = InventoryBinaryCodec.Serialize(saved)[..^2];
        v1[0] = 1;
        InventoryContainer loaded = new(PlayerInventoryLayout.TotalCapacity);

        InventoryBinaryCodec.TryDeserializeInto(v1, loaded).Should().BeTrue();

        loaded.GetSlot(5).Should().Be(s_gear);
    }

    [Fact]
    public void SocketedItem_NeverStacks_AndGemsOfOneKindAndLevelDo()
    {
        ItemSlot plain = new(1U, 1);
        (plain with { Sockets = default(ItemSockets).With(0, new Gem(1)) }).IsStackable.Should().BeFalse();
        plain.IsStackable.Should().BeTrue();

        ItemSlot gem = new(Gem.Of(GemKind.Ruby, 1).ItemId, 3);
        gem.IsStackable.Should().BeTrue("loose gems of one kind and level carry no instance data, so they stack");
    }
}
