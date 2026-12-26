// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.War;
using Carbon.Economy.Trading;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Application.World.Treasure;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Persistence;

/// <summary>Saves what changed in the world, in the order that keeps a saved bag from running ahead of what paid for it.</summary>
internal sealed class WorldSaveService
{
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly TraderSalesLedger _sales;
    private readonly TreasureHuntLedger _treasureLedger;
    private readonly CharacterSaveQueue _queue;
    private readonly CharacterExchanges _exchanges;
    private readonly WorldPersistenceFlusher _flusher;
    private readonly BountyProgressBook? _bounties;
    private readonly CodexSaver _codex;
    private readonly TowerLedger _tower;
    private readonly RiftProgressSaves? _rift;
    private readonly OwedCharacters _owed;
    private readonly IWorldClock _clock;
    private readonly WarfieldService _warfield;
    private readonly ILogger _logger;
    private Task _exchangeSave = Task.CompletedTask;
    private bool _exchangeSaveQueued;

    /// <summary>Initializes a new instance of the <see cref="WorldSaveService"/> class.</summary>
    public WorldSaveService(
        Lock gate,
        PlayerRegistry players,
        TraderSalesLedger traderSales,
        TreasureHuntLedger treasureLedger,
        CharacterSaveQueue queue,
        CharacterExchanges exchanges,
        WorldPersistenceFlusher flusher,
        BountyProgressBook? bounties,
        CodexSaver codex,
        TowerLedger tower,
        RiftProgressSaves? rift,
        OwedCharacters owedCharacters,
        IWorldClock clock,
        WarfieldService warfield,
        ILogger logger)
    {
        _gate = gate;
        _players = players;
        _sales = traderSales;
        _treasureLedger = treasureLedger;
        _queue = queue;
        _exchanges = exchanges;
        _flusher = flusher;
        _bounties = bounties;
        _codex = codex;
        _tower = tower;
        _rift = rift;
        _owed = owedCharacters;
        _clock = clock;
        _warfield = warfield;
        _logger = logger;
    }

    /// <summary>Saves trader sales, hunts, characters, chunks and plots. Call with the treasure ledger's gate held.</summary>
    /// <returns>The failures of the stores that failed, or null.</returns>
    // Trader sales first, then hunts, characters, chunks and plots collected under one lock: a saved bag never runs ahead
    // of its hunt (ADR-088) or of the trader's stock, and a plot never runs ahead of its bag (ADR-103). Call with the
    // treasure ledger's gate held. Characters owed after a transfer have left the world, so they are added by hand.
    public async Task<List<Exception>?> SaveRowsGatedAsync(CancellationToken ct)
    {
        List<Exception>? failures = null;
        List<TraderSalesRecord> sales;
        TreasureHuntLedger.Batch hunts;
        WorldPersistenceFlusher.FlushBatch batch;
        List<Guid> traded = [];
        bool owedTravellerHunts = false;

        // One lock for everything: the flush runs beside the tick, so a second lock would let a bag hold a purchase whose
        // trader sale was drained before it.
        lock (_gate)
        {
            sales = _sales.TakeChangedLocked();
            hunts = _treasureLedger.CollectLocked();
            // A record left by a save that failed after its character moved on is older than the owed one.
            foreach (Guid id in _owed.Ids)
            {
                if (_players.FindByCharacter(id) is null)
                {
                    _ = _queue.Discard(id);
                }
            }

            batch = _flusher.CollectLocked(_queue, _players.Values, _clock.CurrentTick);
            _owed.Cover(batch);

            // Leavers included: a hunt that is not saved holds back a whole exchange.
            foreach (CharacterRecord record in batch.Characters)
            {
                if (hunts.HasHuntOf(record.Id) && _exchanges.OwesExchange(record.Id))
                {
                    traded.Add(record.Id);
                }
            }

            // An owed traveller is not collected yet, but its chest and partner rows are in this batch.
            foreach (Guid id in _owed.Ids)
            {
                owedTravellerHunts |= hunts.HasHuntOf(id);
            }

            _owed.PlotsSaving = batch.Farm is not null;
        }

        // Whatever ends the save, a cancelled store or a turn not waited for, the batch comes to its end.
        List<CharacterRecord> owed = [];
        try
        {
            try
            {
                try
                {
                    await _sales.SaveAsync(sales, ct).ConfigureAwait(false);
                }
                catch
                {
                    lock (_gate)
                    {
                        _sales.PutBackLocked(sales);
                    }

                    throw;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                (failures ??= []).Add(ex);
            }

            // After the collect and before the bags: a rift reward in a collected wallet has its day's count stored first.
            if (_rift is not null)
            {
                await _rift.SaveAsync(ct).ConfigureAwait(false);
            }

            bool huntsFailed = false;
            try
            {
                await _treasureLedger.SaveAsync(hunts, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                (failures ??= []).Add(ex);
                huntsFailed = true;
                lock (_gate)
                {
                    HashSet<Guid> held = [];
                    foreach (CharacterRecord deferred in WorldPersistenceFlusher.DeferUnsavedHunts(
                        _queue, _exchanges, batch, hunts, traded, holdAll: traded.Count > 0 || owedTravellerHunts))
                    {
                        _ = held.Add(deferred.Id);
                    }

                    _flusher.HoldBackPlotsLocked(batch, held);
                    if (traded.Count > 0 || owedTravellerHunts)
                    {
                        _flusher.HoldBackChunksLocked(batch);
                    }
                }
            }

            lock (_gate)
            {
                owed = _owed.AddTo(batch, hunts, huntsFailed, traded.Count > 0 || owedTravellerHunts);
            }

            await _flusher.SaveAsync(batch, ct).ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                _owed.Settle(batch);

                // The owed records stay owed if this failed; they were never marked in flight here.
                foreach (CharacterRecord record in owed)
                {
                    _ = batch.Characters.Remove(record);
                }

                _owed.PlotsSaving = false;
                _flusher.CompleteLocked(_queue, batch);
            }
        }

        if (batch.Failures.Count > 0)
        {
            (failures ??= []).AddRange(batch.Failures);
        }

        return failures;
    }

    /// <summary>
    /// Saves the record of a character that moved to another world: on its own, or, while it is owed, with everything it
    /// is owed with.
    /// </summary>
    public async Task SaveTransferredAsync(CharacterRecord character, CancellationToken ct)
    {
        await _treasureLedger.EnterAsync(ct).ConfigureAwait(false);
        try
        {
            bool owed;
            lock (_gate)
            {
                owed = _owed.Owes(character.Id);
            }

            if (!owed)
            {
                await _flusher.SaveSingleCharacterAsync(character, ct).ConfigureAwait(false);
                return;
            }

            if (await this.SaveRowsGatedAsync(ct).ConfigureAwait(false) is { } failures)
            {
                throw new AggregateException("The transferred character was not saved.", failures);
            }
        }
        finally
        {
            _treasureLedger.Exit();
        }
    }

    /// <summary>
    /// Saves characters, chunks and plots now, off the calling thread, for a commit that may not write a bag ahead of
    /// what it exchanged items with. A save not yet collected takes the later callers with it. Never faults; the caller
    /// checks what is still owed.
    /// </summary>
    public Task SaveExchangesAsync()
    {
        lock (_gate)
        {
            if (!_exchangeSaveQueued)
            {
                _exchangeSaveQueued = true;
                _exchangeSave = Task.Run(this.RunExchangeSaveAsync);
            }

            return _exchangeSave;
        }
    }

    private async Task RunExchangeSaveAsync()
    {
        try
        {
            await _treasureLedger.EnterAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                lock (_gate)
                {
                    _exchangeSaveQueued = false;
                }

                if (await this.SaveRowsGatedAsync(CancellationToken.None).ConfigureAwait(false) is { } failures)
                {
                    _logger.LogWarning(new AggregateException(failures), "Saving before a commit failed; the next flush retries.");
                }
            }
            finally
            {
                _treasureLedger.Exit();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Saving before a commit failed; the next flush retries.");
        }
    }

    /// <summary>Writes everything of the world that is not yet saved.</summary>
    /// <remarks>
    /// Trader sales, chunk deltas and characters are saved independently: a failing store keeps its own rows dirty
    /// for the next flush, but never stops the other stores from saving in this one. The failures are rethrown at
    /// the end (one as-is, several as an <see cref="AggregateException"/>) so the host logs them.
    /// </remarks>
    public async Task FlushAsync(CancellationToken ct)
    {
        List<Exception>? failures = null;
        await _tower.SaveTowerBestAsync(_logger, ct).ConfigureAwait(false);

        // The gate is held over the whole save, so an older farm plot row never lands after a newer one (ADR-103).
        await _treasureLedger.EnterAsync(ct).ConfigureAwait(false);
        try
        {
            failures = await this.SaveRowsGatedAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _treasureLedger.Exit();
        }

        try
        {
            if (_bounties is not null)
            {
                await _bounties.Writer.FlushAsync(only: null, ct).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        try
        {
            await _codex.FlushDirtyAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        // ADR-097: a war result being written is waited for; a failed write was logged and never faults the flush.
        Task? pendingWarSaves;
        lock (_gate)
        {
            pendingWarSaves = _warfield.War?.Results.Saves;
        }

        if (pendingWarSaves is { } warSaves)
        {
            await warSaves.ConfigureAwait(false);
        }

        if (failures is null)
        {
            return;
        }

        ct.ThrowIfCancellationRequested();
        if (failures.Count == 1)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        throw new AggregateException("Persistence flush failed for more than one store; the failed rows stay dirty for the next flush.", failures);
    }
}
