// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Auction;

/// <summary>
/// The world half of the auction house (ADR-086 D7). Prepare (tick) identifies the sender, takes only what leaves them (a
/// listed stack and its fee, a price), holds their saves and builds the record the auction transaction writes; what they
/// receive is in that record only. Complete (tick) gives it, or returns what did not move.
/// </summary>
internal sealed class AuctionWorldService
{
    private readonly HeldCommitQueue<AuctionTicket> _queue;
    private readonly HeldCharacterSettlement _settlement;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly CharacterPersistenceService _persistence;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<GameEconomy?> _economy;
    private readonly Func<Vector2, bool> _isNearAuctioneer;
    private readonly Func<uint, bool> _isPerishable;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong, bool> _isBagLocked;
    private readonly Func<ulong> _currentTick;

    public AuctionWorldService(
        PlayerRegistry players,
        WorldSimulation simulation,
        CharacterPersistenceService persistence,
        HeldCharacterSettlement settlement,
        Func<ItemRules> itemRules,
        Func<GameEconomy?> economy,
        Func<Vector2, bool> isNearAuctioneer,
        Func<uint, bool> isPerishable,
        Action<PlayerState> markInventoryDirty,
        Func<ulong, bool> isBagLocked,
        Func<ulong> currentTick)
    {
        _players = players;
        _simulation = simulation;
        _persistence = persistence;
        _settlement = settlement;
        _itemRules = itemRules;
        _economy = economy;
        _isNearAuctioneer = isNearAuctioneer;
        _isPerishable = isPerishable;
        _markInventoryDirty = markInventoryDirty;
        _isBagLocked = isBagLocked;
        _currentTick = currentTick;
        _queue = new HeldCommitQueue<AuctionTicket>(ticket => ticket.Result = this.PrepareLocked(ticket), this.CompleteLocked);
    }

    public async ValueTask PrepareAsync(AuctionTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        WorldCommandKind kind = ticket.Kind switch
        {
            AuctionRequestKind.Create => WorldCommandKind.AuctionCreate,
            AuctionRequestKind.Buy => WorldCommandKind.AuctionBuy,
            AuctionRequestKind.Cancel => WorldCommandKind.AuctionCancel,
            AuctionRequestKind.Claim => WorldCommandKind.AuctionClaim,
            AuctionRequestKind.Query or _ => WorldCommandKind.AuctionOpen,
        };
        // A save the tick asks for runs here, off the tick, and the request is prepared again (twice at most).
        for (int attempt = 0; ; attempt++)
        {
            ticket.SaveFirst = null;
            if (!await _queue.PrepareAsync(kind, ticket.ConnectionId, ticket).ConfigureAwait(false))
            {
                ticket.Result = AuctionResultCode.Unavailable;
                return;
            }

            if (ticket.SaveFirst is not { } save)
            {
                return;
            }

            if (attempt == 2)
            {
                ticket.Result = AuctionResultCode.Unavailable;
                return;
            }

            await save.ConfigureAwait(false);
        }
    }

    public ValueTask CompleteAsync(AuctionTicket ticket, bool committed)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return _queue.CompleteAsync(ticket, committed);
    }

    public void DrainLocked() => _queue.DrainLocked();

    public void CloseLocked() => _queue.CloseLocked();

    private AuctionResultCode PrepareLocked(AuctionTicket ticket)
    {
        if (!_players.TryGetByConnection(ticket.ConnectionId, out PlayerState? state) || state.IsDead ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return AuctionResultCode.Unavailable;
        }

        ticket.CharacterId = state.SourceCharacter.Id;
        ticket.AccountId = state.SourceCharacter.AccountId;
        ticket.CharacterName = state.SourceCharacter.Name;

        // A query only needs to know who asks; everything else happens at the auctioneer (D2).
        if (ticket.Kind == AuctionRequestKind.Query)
        {
            return AuctionResultCode.Ok;
        }

        if (!_isNearAuctioneer(_simulation.Entities.GetTransform(state.Entity).Position))
        {
            return AuctionResultCode.OutOfReach;
        }

        if (ticket.Kind == AuctionRequestKind.Cancel)
        {
            // Nothing of the character changes, so nothing is held.
            return ticket.Listing?.SellerId == ticket.CharacterId ? AuctionResultCode.Ok : AuctionResultCode.ListingGone;
        }

        // _isBagLocked: a trade, a duel or an earlier held commit. OwesSave: this hold would split a save from its pair.
        if (_isBagLocked(ticket.ConnectionId) || _persistence.OwesSave(ticket.CharacterId))
        {
            return AuctionResultCode.Unavailable;
        }

        if (_settlement.SaveExchangesFirstAsync(ticket.CharacterId) is { } saveFirst)
        {
            ticket.SaveFirst = saveFirst;
            return AuctionResultCode.Ok;
        }

        return ticket.Kind switch
        {
            AuctionRequestKind.Create => this.PrepareCreateLocked(ticket, state),
            AuctionRequestKind.Buy => this.PrepareBuyLocked(ticket, state),
            AuctionRequestKind.Claim => this.PrepareClaimLocked(ticket, state),
            AuctionRequestKind.Query or AuctionRequestKind.Cancel or _ => AuctionResultCode.Invalid,
        };
    }

    private AuctionResultCode PrepareCreateLocked(AuctionTicket ticket, PlayerState state)
    {
        InventoryContainer bag = state.Inventory;

        // Slots past the bag are equipment: a worn item cannot be listed.
        if (ticket.BagSlot < 0 || ticket.BagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            return AuctionResultCode.Invalid;
        }

        ItemSlot source = bag.GetSlot(ticket.BagSlot);
        if (source.IsEmpty || source.ItemId != ticket.ExpectedItemId || source.Quantity != ticket.ExpectedQuantity)
        {
            return AuctionResultCode.SlotChanged;
        }

        if (source.IsPerishable || _isPerishable(source.ItemId) || _economy()?.Items.TryGet(source.ItemId, out ItemCatalogEntry? item) != true)
        {
            return AuctionResultCode.NotSellable;
        }

        ItemSlot[] before = bag.Slots.ToArray();
        if (ticket.Fee > 0L && !state.Wallet.TrySpend(CurrencyKind.Gold, ticket.Fee, CurrencyReason.AuctionFee, _currentTick()).IsOk)
        {
            return AuctionResultCode.NotEnoughGold;
        }

        ticket.Moved = source;
        ticket.Category = (byte)item!.Category;
        ticket.Tier = (byte)Math.Clamp(item.Tier, 0, byte.MaxValue - 1);
        bag.SetSlot(ticket.BagSlot, ItemSlot.Empty);
        _settlement.KeepGoldRoom(state, ticket.Fee);
        return this.HoldAndApplyLocked(ticket, state, before);
    }

    private AuctionResultCode PrepareBuyLocked(AuctionTicket ticket, PlayerState state)
    {
        if (ticket.Listing is not { } listing)
        {
            return AuctionResultCode.ListingGone;
        }

        if (listing.SellerAccount == ticket.AccountId)
        {
            return AuctionResultCode.OwnListing;
        }

        if (listing.Price != ticket.Price)
        {
            return AuctionResultCode.PriceChanged;
        }

        if (!this.Fits(state.Inventory, listing.Item))
        {
            return AuctionResultCode.BagFull;
        }

        if (!state.Wallet.TrySpend(CurrencyKind.Gold, ticket.Price, CurrencyReason.AuctionSale, _currentTick()).IsOk)
        {
            return AuctionResultCode.NotEnoughGold;
        }

        ticket.Moved = listing.Item;
        ticket.Held = true;
        ticket.PriorWrites = _settlement.HoldAsync(ticket.CharacterId);
        ticket.Character = _settlement.BuildRecord(state, listing.Item, bagSlot: -1, gold: 0L);
        _settlement.KeepGoldRoom(state, ticket.Price);
        _settlement.QueueWallet(state);
        _markInventoryDirty(state);
        return AuctionResultCode.Ok;
    }

    private AuctionResultCode PrepareClaimLocked(AuctionTicket ticket, PlayerState state)
    {
        if (ticket.Claim is not { } claim)
        {
            return AuctionResultCode.Invalid;
        }

        if (!claim.Item.IsEmpty && !this.Fits(state.Inventory, claim.Item))
        {
            return AuctionResultCode.BagFull;
        }

        if (!state.Wallet.CanReceive(CurrencyKind.Gold, claim.Gold))
        {
            return AuctionResultCode.WalletFull;
        }

        ticket.Moved = claim.Item;
        ticket.Held = true;
        ticket.PriorWrites = _settlement.HoldAsync(ticket.CharacterId);
        ticket.Character = _settlement.BuildRecord(state, claim.Item, bagSlot: -1, claim.Gold);
        _settlement.KeepGoldRoom(state, claim.Gold);
        return AuctionResultCode.Ok;
    }

    private AuctionResultCode HoldAndApplyLocked(AuctionTicket ticket, PlayerState state, ItemSlot[] before)
    {
        ticket.Held = true;
        ticket.PriorWrites = _settlement.HoldAsync(ticket.CharacterId);
        ticket.Character = _persistence.BuildRecord(state, serializeInventory: true);
        _settlement.QueueBagChanges(ticket.ConnectionId, before, state.Inventory);
        _settlement.QueueWallet(state);
        _markInventoryDirty(state);
        return AuctionResultCode.Ok;
    }

    // The whole stack must fit: the record that is saved holds all of it or the step is refused.
    private bool Fits(InventoryContainer bag, ItemSlot stack)
    {
        InventoryContainer copy = new(bag.Capacity);
        ReadOnlySpan<ItemSlot> slots = bag.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            copy.SetSlot(i, slots[i]);
        }

        return GuildVaultRules.PutInBag(copy, in stack, GuildVaultRules.AnySlot, _itemRules().GetMaxStackSize((ushort)stack.ItemId)) == 0;
    }

    private void CompleteLocked(AuctionTicket ticket, bool committed)
    {
        if (!ticket.Held)
        {
            return;
        }

        ItemSlot stack = ItemSlot.Empty;
        long gold = 0L;
        CurrencyReason reason = CurrencyReason.Refund;
        switch (ticket.Kind)
        {
            case AuctionRequestKind.Create when !committed:
                (stack, gold) = (ticket.Moved, ticket.Fee);
                break;
            case AuctionRequestKind.Buy:
                (stack, gold) = committed ? (ticket.Moved, 0L) : (ItemSlot.Empty, ticket.Price);
                break;
            case AuctionRequestKind.Claim when committed:
                (stack, gold, reason) = (ticket.Moved, ticket.Claim!.Gold, CurrencyReason.AuctionSale);
                break;
            case AuctionRequestKind.Create:
            case AuctionRequestKind.Claim:
            case AuctionRequestKind.Query:
            case AuctionRequestKind.Cancel:
            default:
                break;
        }

        // A listing that was not saved goes back to the slot it came from.
        _settlement.Settle(ticket.CharacterId, stack, ticket.Kind == AuctionRequestKind.Create ? ticket.BagSlot : GuildVaultRules.AnySlot, gold, reason);
    }
}
