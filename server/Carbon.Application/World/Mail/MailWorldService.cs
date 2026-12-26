// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Application.World.Hosting;
using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;

using Carbon.Application.World.Needs;
using Carbon.Application.World.Replication;

namespace Carbon.Application.World.Mail;

/// <summary>
/// The world half of mail (ADR-110 D6), like the auction house's. Prepare (tick) identifies the sender, takes only what
/// leaves them (attached stacks, gold and postage), holds their saves and builds the record the mail transaction writes;
/// what they receive is in that record only. Complete (tick) gives it, or returns what did not move.
/// </summary>
internal sealed class MailWorldService : IPreparedStepWorld<MailTicket>
{
    private readonly HeldCommitQueue<MailTicket> _queue;
    private readonly HeldCharacterSettlement _settlement;
    private readonly BagReplicator _replicator;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly CharacterPersistenceService _persistence;
    private readonly WorldTables _tables;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly NeedsService _needs;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong, bool> _isBagLocked;
    private readonly IWorldClock _clock;

    public MailWorldService(
        PlayerRegistry players,
        WorldSimulation simulation,
        CharacterPersistenceService persistence,
        HeldCharacterSettlement settlement,
        BagReplicator replicator,
        WorldTables tables,
        ChunkWorld2D chunkWorld,
        NeedsService needs,
        Action<PlayerState> markInventoryDirty,
        Func<ulong, bool> isBagLocked,
        IWorldClock clock)
    {
        _players = players;
        _simulation = simulation;
        _persistence = persistence;
        _settlement = settlement;
        _replicator = replicator;
        _tables = tables;
        _chunkWorld = chunkWorld;
        _needs = needs;
        _markInventoryDirty = markInventoryDirty;
        _isBagLocked = isBagLocked;
        _clock = clock;
        _queue = new HeldCommitQueue<MailTicket>(ticket => ticket.Result = this.PrepareLocked(ticket), this.CompleteLocked);
    }

    /// <summary>Gets the tick queue; the world completes, drains and closes it.</summary>
    public HeldCommitQueue<MailTicket> Commits => _queue;

    /// <inheritdoc/>
    public ValueTask CompleteAsync(MailTicket ticket, bool committed) => _queue.CompleteAsync(ticket, committed);

    public async ValueTask PrepareAsync(MailTicket ticket)
    {
        System.ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        ArgumentNullException.ThrowIfNull(ticket);
        WorldCommandKind kind = ticket.Kind switch
        {
            MailRequestKind.Send => WorldCommandKind.MailSend,
            MailRequestKind.Claim => WorldCommandKind.MailClaim,
            MailRequestKind.Query or MailRequestKind.Delete or MailRequestKind.Read or MailRequestKind.Arrived or _ => WorldCommandKind.MailOpen,
        };
        // A save the tick asks for runs here, off the tick, and the request is prepared again (twice at most).
        for (int attempt = 0; ; attempt++)
        {
            ticket.SaveFirst = null;
            if (!await _queue.PrepareAsync(kind, ticket.ConnectionId, ticket).ConfigureAwait(false))
            {
                ticket.Result = MailResultCode.Unavailable;
                return;
            }

            if (ticket.SaveFirst is not { } save)
            {
                return;
            }

            if (attempt == 2)
            {
                ticket.Result = MailResultCode.Unavailable;
                return;
            }

            await save.ConfigureAwait(false);
        }
    }

    private MailResultCode PrepareLocked(MailTicket ticket)
    {
        if (!_players.TryGetByConnection(ticket.ConnectionId, out PlayerState? state) || !_simulation.Entities.HasTransform(state.Entity))
        {
            return MailResultCode.Unavailable;
        }

        ticket.CharacterId = state.SourceCharacter.Id;
        ticket.CharacterName = state.SourceCharacter.Name;

        // The unread count shows everywhere; everything else happens at a mailbox (D1), alive.
        if (ticket.AtMailbox && state.IsDead)
        {
            return MailResultCode.Unavailable;
        }

        if (ticket.AtMailbox && !this.IsNearMailbox(_simulation.Entities.GetTransform(state.Entity).Position))
        {
            return MailResultCode.OutOfReach;
        }

        if (ticket.Kind is not (MailRequestKind.Send or MailRequestKind.Claim))
        {
            return MailResultCode.Ok;
        }

        // _isBagLocked: a trade, a duel or an earlier held commit. OwesSave: this hold would split a save from its pair.
        if (_isBagLocked(ticket.ConnectionId) || _persistence.OwesSave(ticket.CharacterId))
        {
            return MailResultCode.Unavailable;
        }

        if (_settlement.SaveExchangesFirstAsync(ticket.CharacterId) is { } saveFirst)
        {
            ticket.SaveFirst = saveFirst;
            return MailResultCode.Ok;
        }

        return ticket.Kind == MailRequestKind.Send ? this.PrepareSendLocked(ticket, state) : this.PrepareClaimLocked(ticket, state);
    }

    private MailResultCode PrepareSendLocked(MailTicket ticket, PlayerState state)
    {
        InventoryContainer bag = state.Inventory;
        if (ticket.Lines.Count > MailLimits.MaxItems || ticket.Gold < 0L || ticket.Postage < 0L)
        {
            return MailResultCode.Invalid;
        }

        // Everything is checked before anything moves, so a refused send changes nothing.
        ItemSlot[] moved = new ItemSlot[ticket.Lines.Count];
        for (int i = 0; i < moved.Length; i++)
        {
            MailLine line = ticket.Lines[i];

            // Slots past the bag are equipment: a worn item cannot be sent.
            if (line.BagSlot < 0 || line.BagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
            {
                return MailResultCode.Invalid;
            }

            for (int earlier = 0; earlier < i; earlier++)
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
            if (source.IsPerishable || _needs.IsPerishableFood(source.ItemId))
            {
                return MailResultCode.NotMailable;
            }

            moved[i] = source;
        }

        if (ticket.Gold > state.Wallet.Gold || ticket.Postage > state.Wallet.Gold - ticket.Gold)
        {
            return MailResultCode.NotEnoughGold;
        }

        ItemSlot[] before = bag.Slots.ToArray();
        _ = state.Wallet.TrySpend(CurrencyKind.Gold, ticket.Postage, CurrencyReason.MailPostage, _clock.CurrentTick);
        _ = state.Wallet.TrySpend(CurrencyKind.Gold, ticket.Gold, CurrencyReason.Mail, _clock.CurrentTick, Party(ticket.Counterparty));
        for (int i = 0; i < moved.Length; i++)
        {
            bag.SetSlot(ticket.Lines[i].BagSlot, ItemSlot.Empty);
        }

        _settlement.KeepGoldRoom(state, ticket.Gold + ticket.Postage);
        ticket.Moved = moved;
        ticket.Held = true;
        ticket.PriorWrites = _settlement.HoldAsync(ticket.CharacterId);
        ticket.Character = _persistence.BuildRecord(state, serializeInventory: true);
        _ = _replicator.Stage(state, before);
        _replicator.StageWallet(state);
        _markInventoryDirty(state);
        return MailResultCode.Ok;
    }

    private MailResultCode PrepareClaimLocked(MailTicket ticket, PlayerState state)
    {
        if (ticket.Mail is not { HasContents: true } mail)
        {
            return MailResultCode.MailGone;
        }

        // The whole letter fits or nothing is taken.
        if (!this.Fits(state.Inventory, mail.Items))
        {
            return MailResultCode.BagFull;
        }

        if (!state.Wallet.CanReceive(CurrencyKind.Gold, mail.Gold))
        {
            return MailResultCode.WalletFull;
        }

        ticket.Moved = mail.Items;
        ticket.Held = true;
        ticket.PriorWrites = _settlement.HoldAsync(ticket.CharacterId);
        ticket.Character = _settlement.BuildRecord(state, mail.Items, mail.Gold);
        _settlement.KeepGoldRoom(state, mail.Gold);
        return MailResultCode.Ok;
    }

    private bool Fits(InventoryContainer bag, ReadOnlySpan<ItemSlot> stacks)
    {
        InventoryContainer copy = new(bag.Capacity);
        ReadOnlySpan<ItemSlot> slots = bag.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            copy.SetSlot(i, slots[i]);
        }

        for (int i = 0; i < stacks.Length; i++)
        {
            if (StackTransfer.PutInBag(copy, in stacks[i], StackTransfer.AnySlot, _tables.ItemRules.GetMaxStackSize((ushort)stacks[i].ItemId)) != 0)
            {
                return false;
            }
        }

        return true;
    }

    private void CompleteLocked(MailTicket ticket, bool committed)
    {
        if (!ticket.Held)
        {
            return;
        }

        if (ticket.Kind == MailRequestKind.Claim)
        {
            _settlement.Settle(
                ticket.CharacterId,
                committed ? ticket.Moved : [],
                [],
                committed ? ticket.Mail!.Gold : 0L,
                CurrencyReason.Mail,
                Party(ticket.Counterparty));
            return;
        }

        if (committed)
        {
            _settlement.Settle(ticket.CharacterId, [], [], 0L, CurrencyReason.Refund, 0UL);
            return;
        }

        // A letter that was not saved goes back to the slots it came from.
        Span<int> from = stackalloc int[MailLimits.MaxItems];
        for (int i = 0; i < ticket.Moved.Length; i++)
        {
            from[i] = ticket.Lines[i].BagSlot;
        }

        _settlement.Settle(ticket.CharacterId, ticket.Moved, from, ticket.Gold + ticket.Postage, CurrencyReason.Refund, 0UL);
    }

    // A character has no network id while offline: the ledger names it by the first half of its id.
    private static ulong Party(Guid characterId)
    {
        Span<byte> bytes = stackalloc byte[16];
        _ = characterId.TryWriteBytes(bytes);
        return System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    }
    private bool IsNearMailbox(Vector2 position) => StationReach.IsNearStructure(
        _chunkWorld.Buildings, position, _chunkWorld.TileSize, StructureKind.Mailbox, StructureKind.Mailbox, InteractionReach.Of(StructureKind.Mailbox).WholeTiles);

}
