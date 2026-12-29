// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;

namespace Carbon.Application.World.Replication;

/// <summary>
/// What a stack on the ground is to a viewer: item or currency, quantity, and the owner with the protection left. Called
/// only under the world lock.
/// </summary>
internal sealed class LootSpawnIdentity
{
    private readonly GroundLootBook _book;
    private readonly WorldTables _tables;
    private readonly IWorldClock _clock;
    private readonly Func<Guid, ulong> _ownerNetworkId;
    private readonly ushort _tickRate;

    /// <summary>Initializes a new instance of the <see cref="LootSpawnIdentity"/> class.</summary>
    /// <param name="book">What lies on the ground.</param>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="ownerNetworkId">
    /// Current player network id of an online character (0 when offline), so a reconnected owner is replicated under its
    /// new id; offline, the id recorded at the kill is replicated.
    /// </param>
    /// <param name="tickRate">Fixed simulation tick rate (loot protection time).</param>
    public LootSpawnIdentity(GroundLootBook book, WorldTables tables, IWorldClock clock, Func<Guid, ulong> ownerNetworkId, ushort tickRate)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _ownerNetworkId = ownerNetworkId ?? throw new ArgumentNullException(nameof(ownerNetworkId));
        _tickRate = tickRate;
    }

    /// <summary>Builds the replicated identity of ground stack <paramref name="networkId"/>.</summary>
    public bool TryResolve(ulong networkId, out SpawnIdentity identity)
    {
        if (!_book.TryGet(networkId, out GroundDrop entry))
        {
            identity = default;
            return false;
        }

        ulong now = _clock.CurrentTick;
        bool isProtected = entry.IsProtectedAt(now);
        ItemSlot item = entry.Item;
        identity = SpawnIdentity.Unknown with
        {
            Kind = EntityKind.LootDrop,
            Name = entry.Currency switch
            {
                CurrencyKind.Gold => "Gold",
                CurrencyKind.Diamond => "Diamonds",
                _ => _tables.ItemRules.GetDisplayName(item.ItemId),
            },
            Archetype = entry.IsCurrency ? (ushort)0 : (ushort)item.ItemId,
            LootCount = entry.IsCurrency ? (int)Math.Min(int.MaxValue, entry.CurrencyAmount) : item.Quantity,
            WeaponUpgrade = entry.IsCurrency ? (byte)0 : ItemEnhancementPolicy.GetUpgradeLevel(in item),
            WeaponEnchantLines = entry.IsCurrency ? (byte)0 : _tables.ItemRules.Enchantments.GetGlow(item.Enchantments).Pack(),
            LootCurrency = (LootCurrency)entry.Currency,
            LootOwnerNetworkId = isProtected ? this.OwnerNetworkId(in entry) : 0UL,
            LootProtectionMs = entry.ProtectionMillisecondsAt(now, _tickRate),
        };
        return true;
    }

    private ulong OwnerNetworkId(in GroundDrop entry)
    {
        ulong current = _ownerNetworkId(entry.OwnerCharacterId);
        return current != 0UL ? current : entry.OwnerNetworkId;
    }
}
