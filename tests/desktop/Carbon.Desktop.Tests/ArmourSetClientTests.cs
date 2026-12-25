// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Hud.ItemCells;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Ui.Skin;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-087 D5 to D7 on the client: the synced sets give the server's stats, and the tooltip shows them.</summary>
public sealed class ArmourSetClientTests
{
    private static readonly SyncedItemCatalog s_items = new();

    [Fact]
    public void Apply_SyncedConfig_ComputesTheSameStatsAsTheServer()
    {
        SyncedItemCatalog client = new();
        client.Apply(Sync(null)).Should().BeTrue();
        ItemRules server = GameEconomy.LoadFromDirectory(RepositoryPaths.ConfigDirectory).ItemRules;
        ProgressionConfig progression = ProgressionConfig.LoadShippedDefaults();

        foreach (string set in (string[])["leather", "iron", "crystal", "wildhide", "chitin", "stormscale"])
        {
            InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);
            uint[] members = [.. server.ItemSets.All.ToArray().Single(s => s.Id == set).ItemIds];
            for (int i = 0; i < members.Length; i++)
            {
                inventory.SetSlot(PlayerInventoryLayout.HeadSlot + i, new ItemSlot(members[i], 1, 0, 100f));
            }

            CharacterStatCalculator.Compute(client.Rules, progression, ushort.MaxValue, inventory, byte.MaxValue, null)
                .Should().Be(CharacterStatCalculator.Compute(server, progression, ushort.MaxValue, inventory, byte.MaxValue, null));
        }
    }

    [Fact]
    public void Apply_SyncedSets_ReplaceTheShippedCopy_AndABadDocumentKeepsTheLastRules()
    {
        SyncedItemCatalog client = new();

        client.Apply(Sync("{\"version\":1,\"sets\":[]}")).Should().BeTrue();
        client.Rules.ItemSets.All.Length.Should().Be(0);
        ItemRules good = client.Rules;
        client.Apply(Sync("{\"sets\":[{\"id\":\"x\"}]}")).Should().BeFalse();
        client.Rules.Should().BeSameAs(good);
    }

    [Fact]
    public void Tooltip_WornSetPiece_ShowsTheSetTheCountAndTheReachedThreshold()
    {
        ItemSlot[] slots = Slots(head: "leather_cap", chest: "leather_tunic");
        List<UiTextLine> lines = [];

        CardText.Build(s_items, in slots[PlayerInventoryLayout.HeadSlot], PlayerInventoryLayout.HeadSlot, lines, slots);

        lines.Select(l => l.Text).Should().Contain("Leather Set (2/4)");
        lines.Single(l => l.Text == "(2) +5% stamina regen").Color.Should().Be(UiPalette.SuccessText);
        lines.Single(l => l.Text == "(4) +3% move speed").Color.Should().Be(UiPalette.TextMuted);
        lines.Should().NotContain(l => l.Text.StartsWith("Equip:", System.StringComparison.Ordinal), "it is already worn");
    }

    [Fact]
    public void Tooltip_BagPiece_ShowsTheBonusesGainedAndLostAgainstTheWornPiece()
    {
        ItemSlot[] slots = Slots(head: "leather_cap", chest: "leather_tunic", legs: "iron_leggings");
        slots[10] = Piece("iron_helmet");
        List<UiTextLine> lines = [];

        CardText.Build(s_items, in slots[10], 10, lines, slots);

        lines.Select(l => l.Text).Should().Contain("Equip: gain Iron Set (2) +4% armor");
        lines.Select(l => l.Text).Should().Contain("Equip: lose Leather Set (2) +5% stamina regen");
    }

    [Fact]
    public void Update_WhenTheWornArmorChanges_RebuildsTheLines()
    {
        ItemCard card = new();
        ItemSlot[] slots = Slots(head: "leather_cap");
        ItemSlot hovered = slots[PlayerInventoryLayout.HeadSlot];
        card.Fill(s_items, null, in hovered, PlayerInventoryLayout.HeadSlot, slots, -1);
        int before = card.Content.Version;

        slots[PlayerInventoryLayout.ChestSlot] = Piece("leather_tunic");
        card.Fill(s_items, null, in hovered, PlayerInventoryLayout.HeadSlot, slots, -1);

        card.Content.Version.Should().NotBe(before);
        List<UiTextLine> lines = [];
        card.Content.CopyLines(lines);
        lines.Select(l => l.Text).Should().Contain("Leather Set (2/4)");
    }

    private static ItemSlot Piece(string code) => new(s_items.Rules.ItemCatalog.ResolveId(code), 1, 0, 100f);

    private static ItemSlot[] Slots(string head, string? chest = null, string? legs = null)
    {
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        slots[PlayerInventoryLayout.HeadSlot] = Piece(head);
        slots[PlayerInventoryLayout.ChestSlot] = chest is null ? ItemSlot.Empty : Piece(chest);
        slots[PlayerInventoryLayout.LegsSlot] = legs is null ? ItemSlot.Empty : Piece(legs);
        return slots;
    }

    private static ConfigCatalog Sync(string? itemSets)
    {
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in (string[])["items", "recipes", "enhancement", "repair", "enchantments", "lucky_wheel", "item_sets"])
        {
            byte[] utf8 = name == "item_sets" && itemSets is not null
                ? System.Text.Encoding.UTF8.GetBytes(itemSets)
                : File.ReadAllBytes(RepositoryPaths.ConfigFile(name + ".json"));
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1, utf8));
        }

        return new ConfigCatalog(1, entries);
    }
}
