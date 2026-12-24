// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Trading;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Farming;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Application.World.Treasure;

namespace Carbon.Application.World.Persistence;

/// <summary>Saves what changed in the world, in the order that keeps a saved bag from running ahead of what paid for it.</summary>
internal sealed class WorldSaveService
{
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly TradeService _trade;
    private readonly TreasureHuntLedger _treasureLedger;
    private readonly CharacterPersistenceService _persistence;
    private readonly WorldPersistenceFlusher _flusher;
    private readonly WorldBountyCoordinator _worldBounties;
    private readonly WorldCodexCoordinator _codex;
    private readonly TowerService _tower;
    private readonly RiftService _rift;
    private readonly FarmingService _farming;
    private readonly IWorldClock _clock;
    private readonly TimeProvider _time;
    private readonly Func<Task?> _warSaves;

    /// <summary>Initializes a new instance of the <see cref="WorldSaveService"/> class.</summary>
    public WorldSaveService(
        Lock gate,
        PlayerRegistry players,
        TradeService trade,
        TreasureHuntLedger treasureLedger,
        CharacterPersistenceService persistence,
        WorldPersistenceFlusher flusher,
        WorldBountyCoordinator worldBounties,
        WorldCodexCoordinator codex,
        TowerService tower,
        RiftService rift,
        FarmingService farming,
        IWorldClock clock,
        TimeProvider time,
        Func<Task?> warSaves)
    {
        _gate = gate;
        _players = players;
        _trade = trade;
        _treasureLedger = treasureLedger;
        _persistence = persistence;
        _flusher = flusher;
        _worldBounties = worldBounties;
        _codex = codex;
        _tower = tower;
        _rift = rift;
        _farming = farming;
        _clock = clock;
        _time = time;
        _warSaves = warSaves;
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

        // One lock for everything: the flush runs beside the tick, so a second lock would let a bag hold a purchase whose
        // trader sale was drained before it.
        lock (_gate)
        {
            sales = _trade.DrainDirtyLocked();
            hunts = _treasureLedger.CollectLocked();
            foreach (PlayerState state in _players.Values)
            {
                // Read before the characters are collected, which clears the mark.
                Guid id = state.SourceCharacter.Id;
                if (hunts.HasHuntOf(id) && _persistence.HasTraded(id))
                {
                    traded.Add(id);
                }
            }

            // A record left by a save that failed after its character moved on is older than the owed one.
            foreach (Guid id in _farming.OwedCharacters)
            {
                if (_players.FindByCharacter(id) is null)
                {
                    _persistence.DiscardPending(id);
                }
            }

            batch = _flusher.CollectLocked(_persistence, _players.Values, _clock.CurrentTick, _time.GetUtcNow());
            _farming.PlotsSaving = batch.Farm is not null;
        }

        try
        {
            try
            {
                await _trade.SaveAsync(sales, ct).ConfigureAwait(false);
            }
            catch
            {
                lock (_gate)
                {
                    _trade.RequeueLocked(sales);
                }

                throw;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        // After the collect and before the bags: a rift reward in a collected wallet has its day's count stored first.
        await _rift.SaveRiftProgressAsync(ct).ConfigureAwait(false);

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
                foreach (CharacterRecord deferred in WorldPersistenceFlusher.DeferUnsavedHunts(_persistence, batch, hunts, traded))
                {
                    _ = held.Add(deferred.Id);
                }

                _flusher.HoldBackPlotsLocked(batch, held);
            }
        }

        List<CharacterRecord> owed;
        lock (_gate)
        {
            owed = _farming.AddOwedLocked(batch, hunts, huntsFailed, traded.Count > 0);
        }

        await _flusher.SaveAsync(batch, ct).ConfigureAwait(false);
        lock (_gate)
        {
            _farming.SettleOwedLocked(batch);

            // The owed records stay owed if this failed; they were never marked in flight here.
            foreach (CharacterRecord record in owed)
            {
                _ = batch.Characters.Remove(record);
            }

            _farming.PlotsSaving = false;

            _flusher.CompleteLocked(_persistence, batch);
        }

        if (batch.Failures.Count > 0)
        {
            (failures ??= []).AddRange(batch.Failures);
        }

        return failures;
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
        await _tower.SaveTowerBestAsync(ct).ConfigureAwait(false);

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
            await _worldBounties.FlushDirtyAsync(ct).ConfigureAwait(false);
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
            pendingWarSaves = _warSaves();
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
