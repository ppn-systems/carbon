// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.Persistence;
using Carbon.Application.World.Core.Persistence;
using Carbon.Economy.Tower;
using Carbon.Primitives.Random;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Tower;

/// <summary>
/// Each climber's progress in the tower, one book for the server: what is stored, and the floors that were passed and wait
/// to be. Storing a floor is what pays it, once (ADR-225 D4). Its gate is a leaf.
/// </summary>
internal sealed class TowerLedger
{
    private readonly TowerStore _store;
    private readonly Lock _gate = new();
    private readonly ChangedRows<int> _unsaved;
    private TowerTable? _table;
    private GameplayKey _key;

    public TowerLedger(TowerStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _unsaved = new ChangedRows<int>(_gate);
    }

    /// <summary>Gets or sets who hands a floor's pay to the climber, once it is stored. Only the tower world has one.</summary>
    public Func<Guid, TowerPaidFloor, Task>? Paid { get; set; }

    /// <summary>Says what floors pay with; every world sets the same.</summary>
    /// <param name="table">The tower.</param>
    /// <param name="key">A key that outlives a restart, so a floor's roll is the same in every run.</param>
    public void Use(TowerTable? table, GameplayKey key)
    {
        _table = table;
        _key = key;
    }

    /// <summary>Notes a passed floor; the next save stores and pays it.</summary>
    public void NoteTowerBest(Guid characterId, int floor)
    {
        lock (_gate)
        {
            _unsaved.Set(characterId, Math.Max(floor, this.GetUnsavedTowerBest(characterId)));
        }
    }

    /// <summary>Gets the best floor that is not stored yet, or 0.</summary>
    public int GetUnsavedTowerBest(Guid characterId) => _unsaved.TryGet(characterId, out int floor) ? floor : 0;

    /// <summary>Reads the character's progress, a floor that is not stored yet included.</summary>
    public async Task<TowerProgressRecord> LoadTowerProgressAsync(Guid characterId)
    {
        // Memory first: a save that ends while the row is read forgets the floor only after the store holds it.
        int unsaved = this.GetUnsavedTowerBest(characterId);
        TowerProgressRecord row = await _store.LoadAsync(characterId).ConfigureAwait(false);
        return row with { HighestFloor = Math.Max(row.HighestFloor, unsaved) };
    }

    /// <summary>
    /// Stores every floor that waits and hands out what it newly pays; one that fails is logged and tried again by the
    /// next call. A stored floor whose answer was lost pays nothing the second time: its pay waits at the keeper.
    /// </summary>
    public Task SaveTowerBestAsync(ILogger logger, CancellationToken ct) =>
        _unsaved.SaveAsync(this.StoreAsync, ex => logger.StoreFailed(ex, "Tower progress"), ct);

    /// <summary>Takes up to <paramref name="most"/>, or everything, out of what waits.</summary>
    public Task<TowerProgressRecord> TakeWaitingAsync(Guid characterId, TowerProgressRecord? most = null) =>
        _store.TakeWaitingAsync(characterId, most);

    /// <summary>Puts back what could not be handed over.</summary>
    public Task HoldAsync(Guid characterId, TowerProgressRecord held) => _store.HoldAsync(characterId, held);

    private async Task StoreAsync(Guid characterId, int floor, CancellationToken ct)
    {
        IReadOnlyList<TowerPaidFloor> paid = await _store.PassAsync(characterId, floor, this.PayOf, ct).ConfigureAwait(false);
        if (this.Paid is not { } hand)
        {
            return;
        }

        // Not awaited: the hand-over waits for a tick, and a save must not (a stopping world has none left).
        foreach (TowerPaidFloor one in paid)
        {
            _ = hand(characterId, one);
        }
    }

    private TowerProgressRecord PayOf(Guid characterId, int floor)
    {
        TowerTable table = _table ?? throw new InvalidOperationException("The tower ledger has no tower to pay from.");
        DeterministicRandom random = TowerPayRoller.CreateRandom(_key, characterId, floor);
        TowerPay pay = table.Roll(floor, ref random);
        TowerHolding[] items = new TowerHolding[pay.Items.Count];
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = new TowerHolding(pay.Items[i].ItemId, pay.Items[i].Count);
        }

        return new TowerProgressRecord(0, pay.Gold, items);
    }
}
