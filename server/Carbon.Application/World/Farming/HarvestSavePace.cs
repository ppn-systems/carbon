// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;

namespace Carbon.Application.World.Farming;

/// <summary>
/// When a harvest is saved. A harvested crop is in the bag before its plot is saved, so both are saved together: at once,
/// and then at most once a second however fast players reap.
/// </summary>
internal sealed class HarvestSavePace(Late<SaveSoon> saves, IWorldClock clock, ushort tickRate)
{
    private readonly HashSet<Guid> _unsavedHarvesters = [];
    private bool _due;
    private ulong _nextTick;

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
        if (_due && clock.CurrentTick >= _nextTick)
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
        Task save = saves.Value.AskAsync();

        // A new one, not the one an earlier harvest still waits in: the next waits a second.
        if (!ReferenceEquals(save, this.HarvestSave))
        {
            _nextTick = clock.CurrentTick + tickRate;
            this.HarvestSave = save;
        }
    }
}
