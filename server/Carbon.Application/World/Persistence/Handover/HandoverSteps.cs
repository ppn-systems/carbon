// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Players;
using Carbon.Economy.Handover;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>
/// The two world steps around the commit of a handover, the same for every feature (ADR-182 D2). Prepare (tick) asks the
/// feature what changes hands, takes what leaves, holds the character's saves and builds the record the commit writes.
/// Complete (tick) releases them and gives what the outcome says. Everything but the submits runs under the world lock.
/// </summary>
/// <typeparam name="TTicket">The operation passed between the two sides.</typeparam>
internal sealed class HandoverSteps<TTicket> : IClosesWithWorld, IPreparedStepWorld<TTicket>
    where TTicket : class, IPreparedTicket<TTicket>
{
    private readonly HeldCommitQueue<TTicket> _queue;
    private readonly IHandoverFeature<TTicket> _feature;
    private readonly HoldAdmission _admission;
    private readonly CharacterHold _hold;
    private readonly KeptGoldRoom _room;
    private readonly GoodsDelivery _delivery;
    private readonly BagNews _news;
    private readonly IWorldClock _clock;

    public HandoverSteps(
        IHandoverFeature<TTicket> feature,
        HoldAdmission admission,
        CharacterHold hold,
        KeptGoldRoom room,
        GoodsDelivery delivery,
        BagNews news,
        IWorldClock clock)
    {
        _feature = feature;
        _admission = admission;
        _hold = hold;
        _room = room;
        _delivery = delivery;
        _news = news;
        _clock = clock;
        _queue = new HeldCommitQueue<TTicket>(this.PrepareLocked, this.CompleteLocked);
    }

    /// <summary>Gets the tick queue; the world completes, drains and closes it.</summary>
    public HeldCommitQueue<TTicket> Commits => _queue;

    /// <inheritdoc/>
    public void FailPending()
    {
    }

    /// <inheritdoc/>
    public void CloseLocked() => _queue.CloseLocked();

    /// <inheritdoc/>
    public ValueTask CompleteAsync(TTicket ticket, bool committed) => _queue.CompleteAsync(ticket, committed);

    public async ValueTask PrepareAsync(TTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;

        // A save the tick asks for runs here, off the tick, and the request is prepared again (twice at most).
        for (int attempt = 0; ; attempt++)
        {
            ticket.SaveFirst = null;
            if (!await _queue.PrepareAsync(_feature.KindOf(ticket), ticket.ConnectionId, ticket).ConfigureAwait(false))
            {
                _feature.Unavailable(ticket);
                return;
            }

            if (ticket.SaveFirst is not { } save)
            {
                return;
            }

            if (attempt == 2)
            {
                _feature.Unavailable(ticket);
                return;
            }

            await save.ConfigureAwait(false);
        }
    }

    private void PrepareLocked(TTicket ticket)
    {
        if (_feature.Meet(ticket) is not { } state)
        {
            return;
        }

        Guid characterId = state.SourceCharacter.Id;
        if (!_admission.Admits(ticket.ConnectionId, characterId))
        {
            _feature.Unavailable(ticket);
            return;
        }

        if (_admission.SaveExchangesFirstAsync(characterId) is { } saveFirst)
        {
            ticket.SaveFirst = saveFirst;
            return;
        }

        if (_feature.Offer(ticket, state) is not { } handover)
        {
            return;
        }

        if (_hold.Refuses(state, handover) is { } why)
        {
            _feature.Refuse(ticket, why);
            return;
        }

        this.HoldLocked(ticket, state, handover);
        _feature.Accept(ticket);
    }

    private void HoldLocked(TTicket ticket, PlayerState state, GoodsHandover handover)
    {
        Guid characterId = state.SourceCharacter.Id;
        ItemSlot[] before = handover.Leaving.Count > 0 ? state.Inventory.Slots.ToArray() : [];
        handover.Take(state.Inventory, state.Wallet, _clock.CurrentTick);
        try
        {
            _room.Keep(state, handover.GoldRoom);
            Task priorWrites = _hold.BeginAsync(characterId);
            CharacterRecord record = _hold.Record(state, handover);
            _news.Tell(state, before, handover);
            ticket.Held = new HeldStep(characterId, record, priorWrites, handover);
        }
        catch
        {
            // Nothing is left half done (D5): no commit will come for this ticket.
            this.EndLocked(characterId, handover, committed: false);
            throw;
        }
    }

    private void CompleteLocked(TTicket ticket, bool committed)
    {
        if (ticket.Held is { } step)
        {
            this.EndLocked(step.CharacterId, step.Handover, committed);
        }
    }

    private void EndLocked(Guid characterId, GoodsHandover handover, bool committed)
    {
        _hold.Release(characterId);
        _room.Release(characterId);
        _delivery.Deliver(characterId, handover.Ending(committed));
    }
}
