// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// A row of one drop per look below the player, for the screenshot tool only (<c>CARBON_UI_PREVIEW=loot-row</c>): one item
/// of each rarity, a forged one, one locked to someone else and a gold pile. The server never hears of them (SRP).
/// </summary>
internal sealed class LootRowPreview
{
    /// <summary>The <c>CARBON_UI_PREVIEW</c> value that asks for the row.</summary>
    public const string Name = "loot-row";

    private const float Spacing = 32f;
    private const float Below = 44f;
    private const byte ForgedLevel = 8;

    private readonly List<RemoteEntityView> _drops = new(8);

    /// <summary>The drops, placed once below the spot the player first stood on.</summary>
    public IReadOnlyList<RemoteEntityView> Drops(IWorldReadModel world, Vector2 playerPosition)
    {
        if (_drops.Count == 0 && playerPosition != Vector2.Zero)
        {
            this.Place(world.Items.Rules.ItemCatalog, playerPosition);
        }

        return _drops;
    }

    private void Place(ItemCatalog catalog, Vector2 player)
    {
        ushort common = First(catalog, ItemRarity.Common);
        this.Add(player, common);
        this.Add(player, First(catalog, ItemRarity.Uncommon));
        this.Add(player, First(catalog, ItemRarity.Rare));
        this.Add(player, First(catalog, ItemRarity.Epic));
        this.Add(player, First(catalog, ItemRarity.Legendary));
        this.Add(player, common, forged: true);
        this.Add(player, First(catalog, ItemRarity.Rare), locked: true);
        this.Add(player, 0, currency: LootCurrency.Gold);
    }

    private void Add(Vector2 player, ushort item, bool forged = false, bool locked = false, LootCurrency currency = LootCurrency.None)
    {
        int index = _drops.Count;
        Vector2 position = player + new Vector2((index - 4f) * Spacing, Below);
        _drops.Add(new RemoteEntityView(
            ulong.MaxValue - (ulong)index,
            EntityKind.LootDrop,
            string.Empty,
            position,
            Vector2.Zero,
            6f,
            0f,
            0f,
            ArchetypeId: item,
            LootCount: currency == LootCurrency.None ? 1 : 250,
            WeaponUpgradeLevel: forged ? ForgedLevel : (byte)0,
            LootCurrency: currency,
            IsLootLocked: locked));
    }

    private static ushort First(ItemCatalog catalog, ItemRarity rarity)
    {
        foreach (ItemCatalogEntry item in catalog.All)
        {
            if (item.Rarity == rarity && item.Id <= ushort.MaxValue)
            {
                return (ushort)item.Id;
            }
        }

        return 0;
    }
}
