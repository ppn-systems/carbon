// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Economy;
using Carbon.Economy.Seasons;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Seasons;

/// <summary>
/// The seasonal events of one world (ADR-109): once a second it reads the calendar and the switch, keeps the festival
/// keeper in Skyhaven while an event runs, and tells each player what runs. A second with nothing new allocates nothing.
/// Call under the world lock.
/// </summary>
internal sealed class SeasonService
{
    private static readonly string[][] s_args =
        [["none"], ["tet"], ["hung_kings"], ["mid_autumn"], ["halloween"], ["christmas"]];

    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly SettlementNpcSpawner _spawner;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly bool _hub;
    private readonly Func<GameEconomy?> _economy;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly SeasonSwitch _switch;
    private ulong _keeper;

    public SeasonService(
        PlayerRegistry players,
        WorldSimulation simulation,
        SettlementNpcSpawner spawner,
        Dictionary<ulong, NpcActorProfile> actors,
        bool hub,
        Func<GameEconomy?> economy,
        OutboundTickBuffer outbound,
        TimeProvider time,
        SeasonSwitch seasonSwitch)
    {
        _players = players;
        _simulation = simulation;
        _spawner = spawner;
        _actors = actors;
        _hub = hub;
        _economy = economy;
        _outbound = outbound;
        _time = time;
        _switch = seasonSwitch;
    }

    /// <summary>Gets the network id of the keeper standing in this world, or 0.</summary>
    public ulong KeeperNetworkId => _keeper;

    public SeasonSwitch Switch => _switch;

    /// <summary>Gets the event running now, by the switch and then the calendar.</summary>
    public SeasonKind Current() => this.Current(out _);

    public SeasonKind Current(out long endsAtUnixSeconds)
    {
        endsAtUnixSeconds = 0L;
        if (_economy() is not { Seasons: { } calendar, Festivals: not null })
        {
            return SeasonKind.None;
        }

        if (_switch.Forced is { } forced)
        {
            return forced;
        }

        if (!calendar.TryGetActive(_time.GetUtcNow().ToUnixTimeSeconds(), out SeasonWindow window))
        {
            return SeasonKind.None;
        }

        endsAtUnixSeconds = window.EndUnix;
        return window.Season;
    }

    /// <summary>Brings the keeper and the players up to date. Run about once a second.</summary>
    public void UpdateLocked(ulong tick)
    {
        SeasonKind season = this.Current(out long endsAt);
        if (_hub)
        {
            this.KeepKeeper(season);
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            PlayerState state = pair.Value;
            if (state.ToldSeason == (int)season)
            {
                continue;
            }

            // A player who has just entered a world where nothing runs still needs no packet.
            bool fresh = state.ToldSeason < 0;
            state.ToldSeason = (int)season;
            ulong connectionId = state.Session.ConnectionId;
            Guid character = state.SourceCharacter.Id;
            bool known = _switch.Told.TryGetValue(character, out (ulong ConnectionId, SeasonKind Season) told) &&
                told.ConnectionId == connectionId;
            if (!fresh || season != SeasonKind.None || (known && told.Season != SeasonKind.None))
            {
                _outbound.Pending.SeasonStatuses.Add(new OutboundSeasonStatus(connectionId, season, endsAt));
            }

            if (known && told.Season == season)
            {
                continue;
            }

            _switch.Told[character] = (connectionId, season);
            if (season != SeasonKind.None)
            {
                this.Notice(connectionId, SystemNoticeKind.SeasonRunning, season, tick);
            }
            else if (known)
            {
                this.Notice(connectionId, SystemNoticeKind.SeasonEnded, told.Season, tick);
            }
        }
    }

    private void Notice(ulong connectionId, SystemNoticeKind kind, SeasonKind season, ulong tick)
    {
        int offset = _outbound.Pending.Recipients.Count;
        _outbound.Pending.Recipients.Add(connectionId);
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, 1, kind, s_args[(int)season], tick));
    }

    private void KeepKeeper(SeasonKind season)
    {
        if (season != SeasonKind.None)
        {
            if (_keeper == 0UL && _economy()?.Festivals is { } festivals)
            {
                _keeper = _spawner.TrySpawnFestivalKeeper(festivals.KeeperTileX, festivals.KeeperTileY);
            }
        }
        else if (_keeper != 0UL)
        {
            if (_simulation.TryGetEntityByNetworkId(_keeper, out Entity npc))
            {
                _simulation.DespawnEntity(npc);
            }

            _ = _actors.Remove(_keeper);
            _keeper = 0UL;
        }
    }
}
