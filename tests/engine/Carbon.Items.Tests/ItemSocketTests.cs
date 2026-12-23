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
        // Written by the version 1 writer before sockets existed: one item in slot 5. Never regenerate it.
        byte[] v1 =
        [
            0x01, 0x2A, 0x00, 0x01, 0x00, 0x05, 0x00, 0x95, 0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x4D,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x48, 0x41, 0x04, 0x00, 0x00, 0x00, 0x00,
            0x01, 0x02, 0x03, 0x05, 0x00, 0x00, 0x00, 0x00, 0x04,
        ];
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
