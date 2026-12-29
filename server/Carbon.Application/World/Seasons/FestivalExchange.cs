// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Seasons;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Seasons;

/// <summary>
/// Trades tokens for goods at the keeper (ADR-109 D3): everything is checked first and the bag changes all at once, so a
/// refused request changes nothing. Call under the world lock.
/// </summary>
internal sealed class FestivalExchange(
    PlayerRegistry players,
    SeasonNow now,
    WorldTables tables,
    FestivalKeeper? keeper,
    BagReplicator replicator,
    CodexDiscoveries codex,
    ICharacterChanges characters)
{
    /// <summary>The most of one offer a request may take.</summary>
    private const int ExchangeLimit = 99;

    public OpStatus TryExchangeLocked(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity)
    {
        if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
        {
            return OpStatus.Forbidden;
        }

        if (quantity is 0 or > ExchangeLimit)
        {
            return OpStatus.Invalid;
        }

        SeasonKind season = now.Current();
        if (season == SeasonKind.None || tables.Festivals?.Get(season) is not { } festival ||
            !festival.TryGetOffer(itemId, out FestivalOffer offer))
        {
            return OpStatus.NotFound;
        }

        if (keeper is null || !keeper.IsBeside(keeperNetworkId, state.Entity))
        {
            return OpStatus.OutOfRange;
        }

        ReadOnlySpan<ItemSlot> slots = state.Inventory.Slots;
        int bag = Math.Min(PlayerInventoryLayout.BagLimit, slots.Length);
        if (!festival.TryTrade(slots[..bag], in offer, quantity, tables.ItemRules.Items, out InventoryContainer after))
        {
            return OpStatus.Conflict;
        }

        for (int i = 0; i < bag; i++)
        {
            ItemSlot slot = after.GetSlot(i);
            if (slot != state.Inventory.GetSlot(i))
            {
                state.Inventory.SetSlot(i, slot);
                replicator.StageSlot(state, (ushort)i);
            }
        }

        codex.RecordItemDiscoveredLocked(state, offer.ItemId);
        characters.MarkDirty(state, inventoryChanged: true);
        return OpStatus.Ok;
    }
}
