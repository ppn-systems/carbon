// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Treasure.Hunts;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Treasure;

/// <summary>
/// The hunts of the characters who are online, and the rows still being read. Call under the world lock.
/// </summary>
internal sealed class RunningHunts(
    TreasureGuards guards, TreasureStatuses statuses, TreasureHuntLedger ledger, HuntingGround ground, TreasureRolls rolls) : IHuntsUnderway
{
    private readonly Dictionary<Guid, TreasureHunt> _hunts = [];
    private readonly Dictionary<Guid, Task> _loads = [];

    public int Count => _hunts.Count;

    public Dictionary<Guid, TreasureHunt>.Enumerator GetEnumerator() => _hunts.GetEnumerator();

    public TreasureHunt? Find(Guid characterId) => _hunts.GetValueOrDefault(characterId);

    /// <summary>The reads of stored rows that have not ended.</summary>
    public IEnumerable<Task> PendingLoads => _loads.Values;

    /// <summary>Whether a stored hunt of this character is still unread, or a won one has not dropped.</summary>
    public bool IsUnsettledLocked(Guid characterId) => _loads.ContainsKey(characterId) || ledger.HasPaymentLocked(characterId);

    public void LoadingLocked(Guid characterId, Task load) => _loads[characterId] = load;

    /// <summary>Drops only this load's marker: the load of a newer visit may still be running.</summary>
    public void LoadedLocked(Guid characterId, Task load)
    {
        if (_loads.TryGetValue(characterId, out Task? current) && current == load)
        {
            _ = _loads.Remove(characterId);
        }
    }

    /// <summary>A stored hunt is running again.</summary>
    public TreasureHunt RestoreLocked(TreasureHuntRecord record)
    {
        TreasureHunt hunt = new(record);
        _hunts[record.CharacterId] = hunt;
        return hunt;
    }

    /// <summary>
    /// A new hunt for the treasure at this tile. Its circle is rolled once and stored, so asking again cannot average the
    /// offset away (ADR-088 D5).
    /// </summary>
    public TreasureHunt BeginLocked(TreasureTable table, PlayerState state, byte tier, (int X, int Y) tile)
    {
        DeterministicRandom random = rolls.NextLocked(rolls.Key, state.Session.PlayerNetworkId);
        (int centreX, int centreY) = table.RollCircleCentre(tile.X, tile.Y, ref random);
        TreasureHunt hunt = this.RestoreLocked(
            new TreasureHuntRecord(state.SourceCharacter.Id, tier, ground.WorldId, tile.X, tile.Y, centreX, centreY));
        ledger.UpsertLocked(hunt.Record);
        return hunt;
    }

    /// <summary>The player's client knows the world: shows it where a loaded hunt stands.</summary>
    public void ShowLocked(PlayerState state)
    {
        if (_hunts.TryGetValue(state.SourceCharacter.Id, out TreasureHunt? hunt))
        {
            statuses.QueueLocked(state.Session.ConnectionId, hunt.Standing, hunt);
        }
    }

    public void GiveUpLocked(PlayerState state, TreasureHunt hunt)
    {
        guards.DespawnLocked(hunt);
        _ = _hunts.Remove(state.SourceCharacter.Id);
        ledger.DeleteLocked(state.SourceCharacter.Id);
        statuses.QueueLocked(state.Session.ConnectionId, TreasureEvent.Abandoned);
    }

    /// <summary>The character left: its guards go, the stored row stays.</summary>
    public void LeaveLocked(Guid characterId)
    {
        if (_hunts.Remove(characterId, out TreasureHunt? hunt))
        {
            guards.DespawnLocked(hunt);
        }
    }

    /// <summary>Forgets a hunt that was won.</summary>
    public void RemoveLocked(Guid characterId) => _ = _hunts.Remove(characterId);
}
