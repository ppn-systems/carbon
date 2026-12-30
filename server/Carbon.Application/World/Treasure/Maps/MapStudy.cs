// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Economy.Treasure;

namespace Carbon.Application.World.Treasure.Maps;

/// <summary>A used map being studied, until there is a hunt or no place for one. Call under the world lock.</summary>
internal sealed class MapStudy(
    PlayerRegistry players,
    BagLocks bags,
    WorldTables tables,
    SiteSearches sites,
    UsedMaps maps,
    RunningHunts hunts,
    TreasureStatuses statuses) : IMapMemory
{
    private readonly Dictionary<Guid, TreasureSearch> _searches = [];
    private readonly List<Guid> _ready = new(4);

    public bool IsStudyingLocked(Guid characterId) => _searches.ContainsKey(characterId);

    /// <summary>The searches of the maps being studied.</summary>
    public IEnumerable<Task> PendingSearches
    {
        get
        {
            foreach (TreasureSearch search in _searches.Values)
            {
                yield return search.Site;
            }
        }
    }

    public void BeginLocked(TreasureTable table, PlayerState state, TreasureMap map, (int X, int Y) from)
    {
        ulong connectionId = state.Session.ConnectionId;
        _searches.Add(state.SourceCharacter.Id, sites.Start(table, state.Session.PlayerNetworkId, connectionId, map, from));
        statuses.QueueLocked(connectionId, TreasureEvent.Searching);
    }

    /// <summary>The character left: the map was not taken yet.</summary>
    public void ForgetLocked(Guid characterId) => _ = _searches.Remove(characterId);

    /// <summary>Ends the studies whose search is done. Runs once per tick.</summary>
    public void StepLocked()
    {
        if (_searches.Count == 0 || tables.Treasure is not { } table)
        {
            return;
        }

        _ready.Clear();
        foreach (KeyValuePair<Guid, TreasureSearch> pair in _searches)
        {
            if (sites.IsReady(pair.Value))
            {
                _ready.Add(pair.Key);
            }
        }

        for (int i = 0; i < _ready.Count; i++)
        {
            this.FinishLocked(table, _ready[i]);
        }
    }

    private void FinishLocked(TreasureTable table, Guid characterId)
    {
        TreasureSearch search = _searches[characterId];
        if (!players.TryGetByConnection(search.ConnectionId, out PlayerState? state))
        {
            _ = _searches.Remove(characterId);
            return;
        }

        // A trade, duel or vault commit holds the bag: the map is taken once it is known.
        if (bags.IsBagLocked(search.ConnectionId) || sites.TrySearchAgain(table, state.Session.PlayerNetworkId, search))
        {
            return;
        }

        _ = _searches.Remove(characterId);
        if (sites.SiteOf(search) is not { } tile || !maps.TryTakeLocked(state, search.MapItemId))
        {
            statuses.QueueLocked(search.ConnectionId, TreasureEvent.NoSite);
            return;
        }

        statuses.QueueLocked(search.ConnectionId, TreasureEvent.Circle, hunts.BeginLocked(table, state, search.Tier, tile));
    }
}
