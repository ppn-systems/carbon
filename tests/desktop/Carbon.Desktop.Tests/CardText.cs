// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Tests;

/// <summary>An item card read back as plain lines.</summary>
internal static class CardText
{
    public static void Build(SyncedItemCatalog items, in ItemSlot item, int slot, List<UiTextLine> lines, ReadOnlySpan<ItemSlot> inventory = default)
    {
        ItemCard card = new();
        card.Fill(items, null, in item, slot, inventory, -1);
        card.Content.CopyLines(lines);
    }

    public static string[] Of(ItemCard card, IWorldReadModel world, in ItemSlot item, int slot = -1)
    {
        List<UiTextLine> lines = [];
        card.Fill(world, world, in item, slot).CopyLines(lines);
        return [.. lines.ConvertAll(static line => line.Text)];
    }
}
