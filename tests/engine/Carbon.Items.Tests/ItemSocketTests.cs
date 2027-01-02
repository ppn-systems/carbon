// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Containers;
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

    // Saves hold these bytes: the codes of levels I to III never move, and IV and V follow after them (ADR-226).
    [Fact]
    public void EveryGem_HasAByteOfItsOwn_NeverZeroOr255_AndTheFirstThreeLevelsKeepTheirs()
    {
        List<byte> codes = [];
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            for (int level = 1; level <= Gem.Levels; level++)
            {
                Gem gem = Gem.Of((GemKind)kind, level);
                (gem.Kind, gem.Level).Should().Be(((GemKind)kind, level));
                if (level <= 3)
                {
                    gem.Code.Should().Be((byte)((kind * 3) + level));
                }

                codes.Add(gem.Code);
            }
        }

        codes.Should().OnlyHaveUniqueItems().And.HaveCount(Gem.Kinds * 5).And.NotContain([0, byte.MaxValue]);
    }

    [Fact]
    public void InventoryCodec_KeepsAGemOfLevelFive()
    {
        InventoryContainer saved = new(PlayerInventoryLayout.TotalCapacity);
        ItemSlot socketed = s_gear with { Sockets = default(ItemSockets).With(0, Gem.Of(GemKind.Ruby, 5)).With(1, Gem.Of(GemKind.Onyx, 5)) };
        saved.SetSlot(5, in socketed);
        InventoryContainer loaded = new(PlayerInventoryLayout.TotalCapacity);

        InventoryBinaryCodec.TryDeserializeInto(InventoryBinaryCodec.Serialize(saved), loaded).Should().BeTrue();

        loaded.GetSlot(5).Sockets[0].Level.Should().Be(5);
        loaded.GetSlot(5).Should().Be(socketed);
    }

    [Fact]
    public void SocketedItem_NeverStacks_AndGemsOfOneKindAndLevelDo()
    {
        ItemSlot plain = new(1U, 1);
        (plain with { Sockets = default(ItemSockets).With(0, new Gem(1)) }).IsStackable.Should().BeFalse();
        plain.IsStackable.Should().BeTrue();

        ItemSlot gem = new(388U, 3);
        gem.IsStackable.Should().BeTrue("loose gems of one kind and level carry no instance data, so they stack");
    }

    [Fact]
    public void With_NoGem_DoesNotOpenASocketNotDrilled()
    {
        ItemSockets none = default;

        none.With(0, default).Should().Be(none, "only drilling opens a socket");
        none.DrillNext().With(1, default).Should().Be(none.DrillNext());
    }
}
