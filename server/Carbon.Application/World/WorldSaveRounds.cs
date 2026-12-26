// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;

namespace Carbon.Application.World;

/// <summary>The save of all worlds: one at a time, a world that owes a character first, and none lost to another's failure.</summary>
public sealed class WorldSaveRounds
{
    private readonly List<AuthoritativeWorld> _worlds;
    private readonly SharedWorldState _shared;
    private readonly FlushTurns _turns = new();

    internal WorldSaveRounds(List<AuthoritativeWorld> worlds, SharedWorldState shared)
    {
        _worlds = worlds;
        _shared = shared;
    }

    /// <summary>Gets or sets who is told how every save of the worlds ended.</summary>
    public IFlushObserver? Observer { get; set; }

    /// <summary>Gets how many character saves are queued and not yet written, over every world.</summary>
    public int PendingCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _worlds.Count; i++)
            {
                count += _worlds[i].PendingSaveCount;
            }

            return count;
        }
    }

    /// <summary>Saves every world. The periodic flush, the save command and the last flush of a shutdown never run side by side.</summary>
    public Task FlushAsync(CancellationToken ct) => _turns.RunAsync(this.FlushObservedAsync, ct);

    /// <summary>Counts what no save has written yet.</summary>
    public UnsavedWorldRows CountUnsaved()
    {
        // A character owed by one world may be held by another: counted once.
        HashSet<Guid> characters = [];
        int chunks = 0;
        for (int i = 0; i < _worlds.Count; i++)
        {
            chunks += _worlds[i].AddUnsaved(characters);
        }

        return new UnsavedWorldRows(characters.Count, chunks);
    }

    private async Task FlushObservedAsync(CancellationToken ct)
    {
        long started = Stopwatch.GetTimestamp();
        try
        {
            await this.FlushWorldsAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            this.Observer?.FlushCompleted(Stopwatch.GetElapsedTime(started), succeeded: false);
            throw;
        }

        this.Observer?.FlushCompleted(Stopwatch.GetElapsedTime(started), succeeded: true);
    }

    private async Task FlushWorldsAsync(CancellationToken ct)
    {
        // A world that owes a character its save goes first: the world holding them writes the newer record after it, in the
        // same flush. A failed world does not keep the others from saving.
        List<AuthoritativeWorld> order = _worlds.FindAll(static world => world.OwesCharacterSaves);
        order.AddRange(_worlds.FindAll(world => !order.Contains(world)));

        List<Exception>? failures = null;
        for (int i = 0; i < order.Count; i++)
        {
            try
            {
                await order[i].FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                (failures ??= []).Add(ex);
            }
        }

        // Achievements are counted apart from the worlds: a world that fails does not lose them.
        if (_shared.AchievementStorage.OrNull is { } achievements)
        {
            try
            {
                await achievements.FlushAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                (failures ??= []).Add(ex);
            }
        }

        if (failures is not null)
        {
            ct.ThrowIfCancellationRequested();
            if (failures.Count == 1)
            {
                ExceptionDispatchInfo.Capture(failures[0]).Throw();
            }

            throw new AggregateException("Not everything was saved.", failures);
        }
    }
}
