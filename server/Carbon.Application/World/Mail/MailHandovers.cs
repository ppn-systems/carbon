// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Streaming;
using System;
using System.Numerics;
using Carbon.Abstractions.Mail;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Economy.Currency;
using Carbon.Economy.Handover;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Mail;

/// <summary>
/// What the mail hands over (ADR-110 D6): a send takes the attached stacks, the gold and the postage; a claim brings the
/// whole letter or nothing.
/// </summary>
internal sealed class MailHandovers(PlayerRegistry players, WorldSimulation simulation, ChunkWorld2D chunkWorld, NeedsService needs)
    : IHandoverFeature<MailTicket>
{
    public WorldCommandKind KindOf(MailTicket ticket) => ticket.Kind switch
    {
        MailRequestKind.Send => WorldCommandKind.MailSend,
        MailRequestKind.Claim => WorldCommandKind.MailClaim,
        MailRequestKind.Query or MailRequestKind.Delete or MailRequestKind.Read or MailRequestKind.Arrived or _ => WorldCommandKind.MailOpen,
    };

    public void Accept(MailTicket ticket) => ticket.Result = MailResultCode.Ok;

    public void Unavailable(MailTicket ticket) => ticket.Result = MailResultCode.Unavailable;

    public void Refuse(MailTicket ticket, HandoverRefusal why) => ticket.Result = why switch
    {
        HandoverRefusal.SlotChanged => MailResultCode.SlotChanged,
        HandoverRefusal.BagFull => MailResultCode.BagFull,
        HandoverRefusal.NotEnoughGold => MailResultCode.NotEnoughGold,
        HandoverRefusal.PurseFull or _ => MailResultCode.WalletFull,
    };

    public PlayerState? Meet(MailTicket ticket)
    {
        if (!players.TryGetByConnection(ticket.ConnectionId, out PlayerState? state) || !simulation.Entities.HasTransform(state.Entity))
        {
            this.Unavailable(ticket);
            return null;
        }

        ticket.CharacterId = state.SourceCharacter.Id;
        ticket.CharacterName = state.SourceCharacter.Name;

        // The unread count shows everywhere; everything else happens at a mailbox (D1), alive.
        if (ticket.AtMailbox && state.IsDead)
        {
            this.Unavailable(ticket);
            return null;
        }

        if (ticket.AtMailbox && !this.IsNearMailbox(simulation.Entities.GetTransform(state.Entity).Position))
        {
            ticket.Result = MailResultCode.OutOfReach;
            return null;
        }

        if (ticket.Kind is not (MailRequestKind.Send or MailRequestKind.Claim))
        {
            this.Accept(ticket);
            return null;
        }

        return state;
    }

    public GoodsHandover? Offer(MailTicket ticket, PlayerState state) =>
        ticket.Kind == MailRequestKind.Send ? this.OfferSend(ticket, state) : OfferClaim(ticket);

    private static GoodsHandover? OfferClaim(MailTicket ticket)
    {
        if (ticket.Mail is not { HasContents: true } mail)
        {
            ticket.Result = MailResultCode.MailGone;
            return null;
        }

        return new GoodsHandover
        {
            Coming = mail.Items,
            ComingGold = mail.Gold,
            ComingReason = CurrencyReason.Mail,
            CounterpartyId = Party(ticket.Counterparty),
        };
    }

    private GoodsHandover? OfferSend(MailTicket ticket, PlayerState state)
    {
        InventoryContainer bag = state.Inventory;
        if (ticket.Lines.Count > MailLimits.MaxItems || ticket.Gold < 0L || ticket.Postage < 0L)
        {
            ticket.Result = MailResultCode.Invalid;
            return null;
        }

        // Everything is checked before anything moves, so a refused send changes nothing.
        LeavingUnits[] leaving = new LeavingUnits[ticket.Lines.Count];
        for (int i = 0; i < leaving.Length; i++)
        {
            MailLine line = ticket.Lines[i];
            if (this.CheckLine(ticket, bag, i) is { } why)
            {
                ticket.Result = why;
                return null;
            }

            leaving[i] = new LeavingUnits(line.BagSlot, bag.GetSlot(line.BagSlot));
        }

        ticket.Attached = Array.ConvertAll(leaving, l => l.Stack);
        return new GoodsHandover
        {
            Leaving = leaving,
            Paid =
            [
                new GoldPayment(ticket.Postage, CurrencyReason.MailPostage),
                new GoldPayment(ticket.Gold, CurrencyReason.Mail, Party(ticket.Counterparty)),
            ],
        };
    }

    private MailResultCode? CheckLine(MailTicket ticket, InventoryContainer bag, int index)
    {
        MailLine line = ticket.Lines[index];

        // Slots past the bag are equipment: a worn item cannot be sent.
        if (line.BagSlot < 0 || line.BagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            return MailResultCode.Invalid;
        }

        for (int earlier = 0; earlier < index; earlier++)
        {
            if (ticket.Lines[earlier].BagSlot == line.BagSlot)
            {
                return MailResultCode.Invalid;
            }
        }

        ItemSlot source = bag.GetSlot(line.BagSlot);
        if (source.IsEmpty || source.ItemId != line.ItemId || source.Quantity != line.Quantity)
        {
            return MailResultCode.SlotChanged;
        }

        // A letter would stop the clock of food that spoils, as a listing would (ADR-086).
        return source.IsPerishable || needs.IsPerishableFood(source.ItemId) ? MailResultCode.NotMailable : null;
    }

    private static ulong Party(Guid characterId)
    {
        Span<byte> bytes = stackalloc byte[16];
        _ = characterId.TryWriteBytes(bytes);
        return System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    }
    private bool IsNearMailbox(Vector2 position) => StationReach.IsNearStructure(
        chunkWorld.Buildings, position, chunkWorld.TileSize, StructureKind.Mailbox, StructureKind.Mailbox, InteractionReach.Of(StructureKind.Mailbox).WholeTiles);
}
