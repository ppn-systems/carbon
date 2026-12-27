// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Streaming;
using System;
using System.Numerics;
using Carbon.Abstractions.Social;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Social;
using Carbon.Economy.Currency;
using Carbon.Economy.Handover;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;

namespace Carbon.Application.World.Storage;

/// <summary>
/// What the guild chest hands over (ADR-085 D5): a deposit and a donation take, a withdrawal brings. The vault's slots as
/// they will be saved are worked out on the ticket.
/// </summary>
internal sealed class GuildVaultHandovers : IHandoverFeature<GuildVaultTicket>
{
    private readonly LivingPlayers _living;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldTables _tables;
    private readonly float _tileSize;
    private readonly bool _hasChest;

    public GuildVaultHandovers(string worldId, LivingPlayers living, ChunkWorld2D chunkWorld, float tileSize, WorldTables tables)
    {
        _hasChest = GuildVaultSite.HasChest(worldId);
        _living = living;
        _chunkWorld = chunkWorld;
        _tileSize = tileSize;
        _tables = tables;
    }

    /// <summary>Gets what is told the connection whose opening of the chest succeeded (ADR-135).</summary>
    public Action<ulong>? Opened { get; init; }

    public WorldCommandKind KindOf(GuildVaultTicket ticket) => WorldCommandKind.GuildVaultOpen + (byte)ticket.Action;

    public void Accept(GuildVaultTicket ticket) => ticket.Result = GuildVaultResult.Ok;

    public void Unavailable(GuildVaultTicket ticket) => ticket.Result = GuildVaultResult.Unavailable;

    public void Refuse(GuildVaultTicket ticket, HandoverRefusal why) => ticket.Result = why switch
    {
        HandoverRefusal.SlotChanged => GuildVaultResult.SlotChanged,
        HandoverRefusal.BagFull => GuildVaultResult.BagFull,
        HandoverRefusal.NotEnoughGold => GuildVaultResult.NotEnoughGold,
        HandoverRefusal.PurseFull or _ => GuildVaultResult.Invalid,
    };

    public PlayerState? Meet(GuildVaultTicket ticket)
    {
        if (!_living.TryGet(ticket.ConnectionId, out PlayerState? state, out Vector2 position) || state.SourceCharacter.Id != ticket.CharacterId)
        {
            this.Unavailable(ticket);
            return null;
        }

        (int x, int y) = GuildVaultSite.Tile;
        if (!_hasChest ||
            !StationReach.CanReachTile(_chunkWorld.Buildings, position, _tileSize, x, y, StationReach.StructureTiles))
        {
            ticket.Result = GuildVaultResult.OutOfReach;
            return null;
        }

        if (ticket.Action == GuildVaultAction.Open)
        {
            this.Opened?.Invoke(ticket.ConnectionId);
            this.Accept(ticket);
            return null;
        }

        return state;
    }

    public GoodsHandover? Offer(GuildVaultTicket ticket, PlayerState state)
    {
        Span<ItemSlot> before = stackalloc ItemSlot[ticket.Vault.Length];
        ticket.Vault.CopyTo(before);
        GoodsHandover? handover = ticket.Action switch
        {
            GuildVaultAction.Deposit => this.OfferDeposit(ticket, state.Inventory),
            GuildVaultAction.Withdraw => OfferWithdrawal(ticket),
            GuildVaultAction.Donate when ticket.Gold > 0 => new GoodsHandover
            {
                Paid = [new GoldPayment(ticket.Gold, CurrencyReason.GuildDonation)],
            },
            GuildVaultAction.Donate or GuildVaultAction.Open or _ => Refused(ticket, GuildVaultResult.Invalid),
        };
        if (handover is null)
        {
            return null;
        }

        for (int i = 0; i < ticket.Vault.Length; i++)
        {
            if (ticket.Vault[i] != before[i])
            {
                ticket.Changed.Add(new GuildVaultSlotRecord((byte)i, ticket.Vault[i]));
            }
        }

        return handover;
    }

    private static GoodsHandover? Refused(GuildVaultTicket ticket, GuildVaultResult why)
    {
        ticket.Result = why;
        return null;
    }

    private static GoodsHandover? OfferWithdrawal(GuildVaultTicket ticket)
    {
        if (ticket.VaultSlot < 0 || ticket.VaultSlot >= ticket.Vault.Length)
        {
            return Refused(ticket, GuildVaultResult.Invalid);
        }

        ItemSlot source = ticket.Vault[ticket.VaultSlot];
        if (source.IsEmpty || (ticket.ExpectedItemId != 0 && source.ItemId != ticket.ExpectedItemId))
        {
            return Refused(ticket, GuildVaultResult.SlotChanged);
        }

        ticket.Moved = GuildVaultRules.Take(ticket.Vault, ticket.VaultSlot, ticket.Quantity);
        return new GoodsHandover { Coming = [ticket.Moved], ComingSlot = ticket.BagSlot };
    }

    private GoodsHandover? OfferDeposit(GuildVaultTicket ticket, InventoryContainer bag)
    {
        if (ticket.BagSlot < 0 || ticket.BagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity) ||
            ticket.VaultSlot >= ticket.Capacity)
        {
            return Refused(ticket, GuildVaultResult.Invalid);
        }

        ItemSlot source = bag.GetSlot(ticket.BagSlot);
        if (source.IsEmpty || source.ItemId > ushort.MaxValue || (ticket.ExpectedItemId != 0 && source.ItemId != ticket.ExpectedItemId))
        {
            return Refused(ticket, GuildVaultResult.SlotChanged);
        }

        // Worked out on a copy: the bag is changed by whoever holds the goods, not by asking how many the vault takes.
        InventoryContainer copy = new(bag.Capacity);
        copy.SetSlot(ticket.BagSlot, source);
        ItemSlot moved = GuildVaultRules.Deposit(
            copy, ticket.Vault, ticket.Capacity, ticket.BagSlot, ticket.VaultSlot, ticket.Quantity,
            _tables.ItemRules.GetMaxStackSize((ushort)source.ItemId));
        if (moved.IsEmpty)
        {
            return Refused(ticket, GuildVaultResult.VaultFull);
        }

        ticket.Moved = moved;
        return new GoodsHandover { Leaving = [new LeavingUnits(ticket.BagSlot, moved)] };
    }
}
