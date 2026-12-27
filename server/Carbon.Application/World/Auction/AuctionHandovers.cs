// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Auction;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items.Auctions;
using Carbon.Economy.Currency;
using Carbon.Economy.Handover;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Auction;

/// <summary>
/// What the auction house hands over (ADR-086 D7): a listed stack and its fee leave, a price leaves and the item comes, or a
/// claim brings what waits.
/// </summary>
internal sealed class AuctionHandovers(LivingPlayers living, Func<Vector2, bool> isNearAuctioneer, NeedsService needs, WorldTables tables)
    : IHandoverFeature<AuctionTicket>
{
    public WorldCommandKind KindOf(AuctionTicket ticket) => ticket.Kind switch
    {
        AuctionRequestKind.Create => WorldCommandKind.AuctionCreate,
        AuctionRequestKind.Buy => WorldCommandKind.AuctionBuy,
        AuctionRequestKind.Cancel => WorldCommandKind.AuctionCancel,
        AuctionRequestKind.Claim => WorldCommandKind.AuctionClaim,
        AuctionRequestKind.Query or _ => WorldCommandKind.AuctionOpen,
    };

    public void Accept(AuctionTicket ticket) => ticket.Result = AuctionResultCode.Ok;

    public void Unavailable(AuctionTicket ticket) => ticket.Result = AuctionResultCode.Unavailable;

    public void Refuse(AuctionTicket ticket, HandoverRefusal why) => ticket.Result = why switch
    {
        HandoverRefusal.SlotChanged => AuctionResultCode.SlotChanged,
        HandoverRefusal.BagFull => AuctionResultCode.BagFull,
        HandoverRefusal.NotEnoughGold => AuctionResultCode.NotEnoughGold,
        HandoverRefusal.PurseFull or _ => AuctionResultCode.WalletFull,
    };

    public PlayerState? Meet(AuctionTicket ticket)
    {
        if (!living.TryGet(ticket.ConnectionId, out PlayerState? state, out Vector2 position))
        {
            this.Unavailable(ticket);
            return null;
        }

        ticket.CharacterId = state.SourceCharacter.Id;
        ticket.AccountId = state.SourceCharacter.AccountId;
        ticket.CharacterName = state.SourceCharacter.Name;

        // A query only needs to know who asks; everything else happens at the auctioneer (D2).
        if (ticket.Kind == AuctionRequestKind.Query)
        {
            this.Accept(ticket);
            return null;
        }

        if (!isNearAuctioneer(position))
        {
            ticket.Result = AuctionResultCode.OutOfReach;
            return null;
        }

        if (ticket.Kind == AuctionRequestKind.Cancel)
        {
            // Nothing of the character changes, so nothing is held.
            ticket.Result = ticket.Listing?.SellerId == ticket.CharacterId ? AuctionResultCode.Ok : AuctionResultCode.ListingGone;
            return null;
        }

        return state;
    }

    public GoodsHandover? Offer(AuctionTicket ticket, PlayerState state) => ticket.Kind switch
    {
        AuctionRequestKind.Create => this.OfferCreate(ticket, state),
        AuctionRequestKind.Buy => OfferBuy(ticket),
        AuctionRequestKind.Claim => OfferClaim(ticket),
        AuctionRequestKind.Query or AuctionRequestKind.Cancel or _ => Refused(ticket, AuctionResultCode.Invalid),
    };

    private static GoodsHandover? Refused(AuctionTicket ticket, AuctionResultCode why)
    {
        ticket.Result = why;
        return null;
    }

    private static GoodsHandover? OfferBuy(AuctionTicket ticket) =>
        ticket.Listing is not { } listing ? Refused(ticket, AuctionResultCode.ListingGone)
        : listing.SellerAccount == ticket.AccountId ? Refused(ticket, AuctionResultCode.OwnListing)
        : listing.Price != ticket.Price ? Refused(ticket, AuctionResultCode.PriceChanged)
        : new GoodsHandover { Paid = [new GoldPayment(ticket.Price, CurrencyReason.AuctionSale)], Coming = [listing.Item] };

    private static GoodsHandover? OfferClaim(AuctionTicket ticket) =>
        ticket.Claim is not { } claim ? Refused(ticket, AuctionResultCode.Invalid)
        : new GoodsHandover
        {
            Coming = claim.Item.IsEmpty ? [] : [claim.Item],
            ComingGold = claim.Gold,
            ComingReason = CurrencyReason.AuctionSale,
        };

    private GoodsHandover? OfferCreate(AuctionTicket ticket, PlayerState state)
    {
        InventoryContainer bag = state.Inventory;

        // Slots past the bag are equipment: a worn item cannot be listed.
        if (ticket.BagSlot < 0 || ticket.BagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            return Refused(ticket, AuctionResultCode.Invalid);
        }

        ItemSlot source = bag.GetSlot(ticket.BagSlot);
        if (source.IsEmpty || source.ItemId != ticket.ExpectedItemId || source.Quantity != ticket.ExpectedQuantity)
        {
            return Refused(ticket, AuctionResultCode.SlotChanged);
        }

        if (source.IsPerishable || needs.IsPerishableFood(source.ItemId) || tables.Items?.TryGet(source.ItemId, out ItemCatalogEntry? item) != true)
        {
            return Refused(ticket, AuctionResultCode.NotSellable);
        }

        ticket.Category = (byte)item!.Category;
        ticket.Tier = (byte)Math.Clamp(item.Tier, 0, byte.MaxValue - 1);
        ticket.Listed = source;
        return new GoodsHandover
        {
            Leaving = [new LeavingUnits(ticket.BagSlot, source)],
            Paid = [new GoldPayment(ticket.Fee, CurrencyReason.AuctionFee)],
        };
    }
}
