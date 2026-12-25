// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Treasure;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Farming;

/// <summary>
/// When a harvest is saved. A harvested crop is in the bag before its plot is saved, so both are saved together: at once,
/// and then at most once a second however fast players reap. A save not yet collected takes the later harvests with it.
/// </summary>
internal sealed class HarvestSavePace
{
    private readonly Lock _gate;
    private readonly TreasureHuntLedger _treasureLedger;
    private readonly Late<WorldSaveService> _saves;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;
    private readonly ILogger _logger;
    private readonly HashSet<Guid> _unsavedHarvesters = [];
    private bool _queued;
    private bool _due;
    private ulong _nextTick;

    public HarvestSavePace(
        Lock gate, TreasureHuntLedger treasureLedger, Late<WorldSaveService> saves, IWorldClock clock, ushort tickRate, ILogger logger)
    {
        _gate = gate;
        _treasureLedger = treasureLedger;
        _saves = saves;
        _clock = clock;
        _tickRate = tickRate;
        _logger = logger;
    }

    /// <summary>Gets the save started by the latest harvest.</summary>
    public Task HarvestSave { get; private set; } = Task.CompletedTask;

    /// <summary>A character harvested. Call under the world lock.</summary>
    public void Request(Guid characterId)
    {
        _ = _unsavedHarvesters.Add(characterId);
        _due = true;
        this.Step();
    }

    /// <summary>Starts the harvest save that is due. Call under the world lock.</summary>
    public void Step()
    {
        if (_due && _clock.CurrentTick >= _nextTick)
        {
            this.Start();
        }
    }

    /// <summary>
    /// Another commit is about to write this bag on its own (ADR-085), so the plots it gained from are saved first. Call
    /// under the world lock.
    /// </summary>
    public Task SaveBeforeHoldAsync(Guid characterId)
    {
        if (_due && _unsavedHarvesters.Contains(characterId))
        {
            this.Start();
        }

        return this.HarvestSave;
    }

    private void Start()
    {
        _due = false;
        _unsavedHarvesters.Clear();
        if (!_queued)
        {
            _queued = true;
            _nextTick = _clock.CurrentTick + _tickRate;
            this.HarvestSave = Task.Run(this.SaveAsync);
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            await _treasureLedger.EnterAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                lock (_gate)
                {
                    _queued = false;
                }

                if (await _saves.Value.SaveRowsGatedAsync(CancellationToken.None).ConfigureAwait(false) is { } failures)
                {
                    _logger.LogWarning(new AggregateException(failures), "Saving a harvest failed; the next flush retries.");
                }
            }
            finally
            {
                _treasureLedger.Exit();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Saving a harvest failed; the next flush retries.");
        }
    }
}
