// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

using Carbon.Application.World.Parties;

namespace Carbon.Application.World.Loot;

/// <summary>
/// Players picking up ground loot: an explicit pickup within a range, and the per-tick auto-collect of nearby stacks.
/// Items go into the bag (changed slots are replicated), gold and diamond piles into the wallet. Called only under the
/// world lock; allocation-free per tick.
/// </summary>
internal sealed class GroundLootPickupService
{
    private readonly WorldSimulation _simulation;
    private readonly GroundLootService _groundLoot;
    private readonly WorldTables _tables;
    private readonly IWorldClock _clock;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Action<PlayerState, uint>? _onItemPickedUp;
    private readonly Func<PlayerState, bool>? _isBagLocked;
    private readonly PartyRewards? _partyRewards;
    private readonly Action<PlayerState>? _markExchanged;
    private readonly Func<Vector2, Vector2, bool> _hasClearLine;
    private readonly List<ulong> _pickupScratch = new(32);

    public GroundLootPickupService(
        WorldSimulation simulation,
        GroundLootService groundLoot,
        WorldTables tables,
        IWorldClock clock,
        OutboundTickBuffer outbound,
        Action<PlayerState> markInventoryDirty,
        Func<Vector2, Vector2, bool> hasClearLine,
        Action<PlayerState, uint>? onItemPickedUp = null, Func<PlayerState, bool>? isBagLocked = null,
        PartyRewards? partyRewards = null,
        Action<PlayerState>? markExchanged = null)
    {
        _markExchanged = markExchanged;
        _hasClearLine = hasClearLine ?? throw new ArgumentNullException(nameof(hasClearLine));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));
        _onItemPickedUp = onItemPickedUp;
        _isBagLocked = isBagLocked;
        _partyRewards = partyRewards;
    }

    /// <summary>Picks up every ground-loot stack within auto-pickup range of <paramref name="playerPos"/> that fits.</summary>
    public void CollectNearbyGroundLoot(PlayerState state, Vector2 playerPos)
    {
        if (_groundLoot.Count == 0)
        {
            return;
        }

        _pickupScratch.Clear();
        _groundLoot.CollectAutoPickupCandidates(playerPos, state.Session.CharacterId, _pickupScratch);
        for (int i = 0; i < _pickupScratch.Count; i++)
        {
            _ = this.TryPickup(state, _pickupScratch[i], GroundDrop.AutoCollectRadius * GroundDrop.AutoCollectRadius);
        }
    }

    /// <summary>
    /// Moves as much of the ground-loot stack <paramref name="lootNetId"/> as fits into the player's bag when it lies within
    /// <paramref name="maxRangeSq"/> and no wall hides it (ADR-139); replicates the changed slots. Returns
    /// <see langword="false"/> when nothing was taken.
    /// </summary>
    public bool TryPickup(PlayerState state, ulong lootNetId, float maxRangeSq)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_isBagLocked?.Invoke(state) == true ||
            !_groundLoot.TryGet(lootNetId, out GroundDrop meta) ||
            !_simulation.TryGetEntityByNetworkId(lootNetId, out Entity lootEnt) ||
            !_simulation.Entities.IsAlive(lootEnt) ||
            !_simulation.Entities.HasTransform(lootEnt) ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
        Vector2 lootPos = _simulation.Entities.GetTransform(lootEnt).Position;
        if (Vector2.DistanceSquared(playerPos, lootPos) > maxRangeSq ||
            !meta.CanBePickedUpBy(state.Session.CharacterId, _clock.CurrentTick) ||
            !_hasClearLine(playerPos, lootPos))
        {
            return false;
        }

        if (meta.IsCurrency)
        {
            return this.TryPickupCurrency(state, lootNetId, lootEnt, lootPos, in meta);
        }

        ItemSlot metaItem = meta.Item;
        int maxStack = _tables.ItemRules.GetMaxStackSize(metaItem.ItemId);
        ReadOnlySpan<ItemSlot> before = state.Inventory.Slots;
        Span<ItemSlot> snapshot = stackalloc ItemSlot[before.Length];
        before.CopyTo(snapshot);

        int remainder = PlayerInventoryLayout.TryAddBagItem(state.Inventory, in metaItem, maxStack);
        if (remainder >= metaItem.Quantity)
        {
            return false;
        }

        ReadOnlySpan<ItemSlot> after = state.Inventory.Slots;
        for (int i = 0; i < after.Length; i++)
        {
            if (snapshot[i] != after[i])
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)i, after[i]));
            }
        }

        _markInventoryDirty(state);
        if (meta.IsFromProp)
        {
            // The chunk that no longer holds the prop is saved together with this bag, whoever felled it.
            _markExchanged?.Invoke(state);
        }

        _onItemPickedUp?.Invoke(state, metaItem.ItemId);
        _groundLoot.ApplyPickup(lootNetId, lootEnt, in meta, remainder);
        return true;
    }

    /// <summary>
    /// Credits a gold or diamond pile to the wallet, persists it and syncs the balance. A pile the wallet cannot take whole
    /// (at its cap) stays on the ground.
    /// </summary>
    private bool TryPickupCurrency(PlayerState state, ulong lootNetId, Entity lootEnt, Vector2 lootPos, in GroundDrop meta)
    {
        // ADR-101 D5: a monster's gold pile is split with the party members near it; the picker keeps the rest.
        long credit = meta.Currency == CurrencyKind.Gold && meta.CreditReason == CurrencyReason.MonsterLoot && _partyRewards is not null
            ? _partyRewards.ShareGoldLocked(state, lootPos, meta.CurrencyAmount)
            : meta.CurrencyAmount;
        if (!state.Wallet.TryCredit(meta.Currency, credit, meta.CreditReason, _clock.CurrentTick).IsOk)
        {
            return false;
        }

        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(state.Session.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        _markInventoryDirty(state); // marks the character dirty, so the new balance is saved with it (ADR-012 D2)
        _groundLoot.ApplyPickup(lootNetId, lootEnt, in meta, 0);
        return true;
    }
}
