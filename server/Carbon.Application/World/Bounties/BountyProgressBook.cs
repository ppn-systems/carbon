// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy.Bounties;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// The bounty progress of all worlds that share a bounty store: it runs what a player does with their board, so that a
/// character who travels keeps their progress. <see cref="BountyBoardMemory"/> holds the boards,
/// <see cref="BountyBoardLoader"/> loads them and <see cref="BountyBoardWriter"/> saves them.
/// </summary>
internal sealed class BountyProgressBook
{
    private readonly IBountyStore _store;
    private readonly IBountyDealer _dealer;
    private readonly BountyBoardMemory _memory = new();
    private readonly BountyBoardLoader _loader;
    private readonly BountyBoardWriter _writer;

    public BountyProgressBook(IBountyStore store, IBountyDealer dealer)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(dealer);
        _store = store;
        _dealer = dealer;
        _loader = new BountyBoardLoader(_memory, store, dealer);
        _writer = new BountyBoardWriter(_memory, store);
    }

    /// <summary>
    /// Forgets the boards of earlier runs (boot). The day counter starts again with each run (ADR-077), so they would come
    /// back when its day numbers come round: none is kept but a board that holds a contract, which waits for its hunter.
    /// </summary>
    public Task ForgetEarlierRunsAsync(CancellationToken ct) => _store.ForgetBoardsWithoutContractAsync(ct);

    /// <summary>Loads the day of a character who entered <paramref name="world"/>, off the tick, so that no kill loads it.</summary>
    public void OnPlayerEntered(Guid characterId, object world, int today, ILogger logger)
    {
        lock (_memory.Gate)
        {
            BountyBoardEntry entry = _memory.GetOrCreateLocked(characterId);
            entry.Holder = world;
            if (entry.IsHydrating || entry.Day.IsLoaded)
            {
                return;
            }

            entry.IsHydrating = true;
        }

        _loader.LoadInBackground(characterId, today, logger);
    }

    /// <summary>
    /// Lets go of a character who left <paramref name="world"/>. Progress that is not in the store yet stays here, where the
    /// next world finds it, until a flush has written it.
    /// </summary>
    public void OnPlayerRemovedLocked(Guid characterId, object world)
    {
        lock (_memory.Gate)
        {
            if (_memory.TryGetLocked(characterId, out BountyBoardEntry? entry) && ReferenceEquals(entry.Holder, world))
            {
                entry.Holder = null;
                _memory.DropIfSavedLocked(characterId);
            }
        }
    }

    /// <summary>Awaits the loads that entering players started.</summary>
    public Task WaitForPendingHydrationsAsync() => _loader.WaitForPendingAsync();

    /// <summary>Loads the day of a character if it is not here, and starts the day it should stand on.</summary>
    public Task EnsureHydratedAsync(Guid characterId, int today, CancellationToken ct) => _loader.EnsureAsync(characterId, today, ct);

    /// <summary>The board as a client of <paramref name="world"/> sees it, on the day it stands on.</summary>
    public (int DayNumber, byte TurnsUsed, BountyContractEntry[] Entries) Show(Guid characterId, object world, int today, long goldCap)
    {
        lock (_memory.Gate)
        {
            BountyBoardEntry entry = _memory.GetOrCreateLocked(characterId);
            entry.Holder = world;
            BountyDay day = entry.Day;
            if (day.IsLoaded && !entry.IsHydrating)
            {
                _ = day.MoveTo(characterId, today, _dealer);
            }

            return (day.IsLoaded ? day.Number : today, day.TurnsUsed, day.Offers(characterId, today, goldCap, _dealer));
        }
    }

    /// <summary>Accepts a contract of the day the request of <paramref name="today"/> was made on.</summary>
    public OpStatus Accept(Guid characterId, object world, int today, int slot)
    {
        lock (_memory.Gate)
        {
            return this.TryOpenLocked(characterId, world, today, out BountyBoardEntry? entry)
                ? this.EndActionLocked(characterId, entry, today, entry.Day.Accept(characterId, slot, _dealer))
                : OpStatus.Conflict;
        }
    }

    /// <summary>Gives up a contract.</summary>
    public OpStatus GiveUp(Guid characterId, object world, int today, int slot)
    {
        lock (_memory.Gate)
        {
            return this.TryOpenLocked(characterId, world, today, out BountyBoardEntry? entry)
                ? this.EndActionLocked(characterId, entry, today, entry.Day.GiveUp(slot))
                : OpStatus.Conflict;
        }
    }

    /// <summary>
    /// Claims a completed contract: <paramref name="pay"/> says whether it could be paid, and only then the slot opens. It
    /// runs under the boards' lock, so that no other request sees the contract between the two.
    /// </summary>
    public OpStatus Claim<TState>(
        Guid characterId, object world, int today, int slot, TState state, Func<TState, BountyContractTemplate, OpStatus> pay)
    {
        lock (_memory.Gate)
        {
            if (!this.TryOpenLocked(characterId, world, today, out BountyBoardEntry? entry) || !entry.Day.CanClaim(slot))
            {
                return OpStatus.Conflict;
            }

            OpStatus paid = pay(state, entry.Day.Contract(slot));
            return paid == OpStatus.Ok ? this.EndActionLocked(characterId, entry, today, entry.Day.Claim(slot)) : paid;
        }
    }

    /// <summary>
    /// Counts a kill, on whatever day the board stands: an accepted contract waits for its hunter. Allocates nothing.
    /// </summary>
    public BountyKill CountKill(Guid characterId, ushort archetypeId)
    {
        lock (_memory.Gate)
        {
            return _memory.TryGetLocked(characterId, out BountyBoardEntry? entry) && !entry.IsHydrating
                ? entry.Day.CountKill(archetypeId)
                : BountyKill.None;
        }
    }

    /// <summary>Writes what changed of every character.</summary>
    public Task FlushDirtyAsync(CancellationToken ct = default) => _writer.FlushAsync(only: null, ct);

    /// <summary>Writes what changed of one character, before they move to another world (ADR-050).</summary>
    public Task FlushCharacterDirtyAsync(Guid characterId, CancellationToken ct = default) => _writer.FlushAsync(characterId, ct);

    // A day that changed since the request was made leaves nothing to act on.
    private bool TryOpenLocked(Guid characterId, object world, int today, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out BountyBoardEntry? entry)
    {
        if (!_memory.TryGetLocked(characterId, out entry) || entry.IsHydrating || !entry.Day.StandsOn(today))
        {
            return false;
        }

        entry.Holder = world;
        return true;
    }

    // A board whose contract has ended goes on to today at once.
    private OpStatus EndActionLocked(Guid characterId, BountyBoardEntry entry, int today, bool done)
    {
        if (!done)
        {
            return OpStatus.Conflict;
        }

        _ = entry.Day.MoveTo(characterId, today, _dealer);
        return OpStatus.Ok;
    }
}
