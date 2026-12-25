// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.World;

namespace Carbon.Application.World.War;

/// <summary>
/// Scheduled guild wars (ADR-097): challenge, answer, sign-up, fight and result, one state machine per war. It lives in
/// the battlefield world: commands are drained and clocks run on that world's tick, under its lock. Players of other
/// worlds are only named here; the moves in and out are queued and run after the tick by the world directory.
/// </summary>
internal sealed partial class GuildWarService
{
    private readonly GuildWarTelling _telling;
    private readonly GuildWarResults _results;
    private readonly GuildWarEnding _ending;
    private readonly GuildWarMuster _muster;
    private readonly GuildWarFighters _fighters;
    private readonly GuildWarKickoff _kickoff;
    private readonly GuildWarBattle _battle;
    private readonly GuildWarDiplomacy _diplomacy;
    private readonly GuildWarInbox _inbox;
    private readonly GuildWarOffers _offers;
    private readonly ushort _tickRate;
    private readonly IWorldClock _clock;
    private readonly IGuildWarRoster _roster;
    private readonly GuildWarMatches _matches;
    private readonly WarBodies _bodies;
    private readonly GuildWarDepartures _departures = new();
    private readonly GuildWarWayHome _wayHome;

    public GuildWarService(
        PlayerRegistry players,
        WorldSimulation simulation,
        StatusEffectService statusEffects,
        float tileSize,
        ushort tickRate,
        IWorldClock clock,
        OutboundTickBuffer outbound,
        IGuildWarRoster roster,
        GuildWarResults results,
        TimeProvider time,
        PlayerProtection protection,
        Action<PlayerState> won,
        WarRecruits recruits,
        ShutdownDoors doors)
    {
        _tickRate = tickRate;
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _matches = new GuildWarMatches(new WarTicks(clock, tickRate));
        _wayHome = new GuildWarWayHome(_matches, _departures, new WarTicks(clock, tickRate));
        _bodies = new WarBodies(simulation, statusEffects, protection, tileSize);
        _results = results ?? throw new ArgumentNullException(nameof(results));
        _telling = new GuildWarTelling(outbound, roster, players, new WarTicks(clock, tickRate));
        _ending = new GuildWarEnding(_bodies, _telling, results, new WarTicks(clock, tickRate), won);
        _offers = new GuildWarOffers(roster);
        _muster = new GuildWarMuster(roster, _departures, _telling, _ending, recruits, new WarTicks(clock, tickRate));
        _fighters = new GuildWarFighters(_matches, _bodies, _telling, roster, _wayHome, protection, new WarTicks(clock, tickRate));
        _kickoff = new GuildWarKickoff(_bodies, _wayHome, _telling, _ending, new WarTicks(clock, tickRate));
        GuildWarFlags flags = new(_bodies, protection, _telling, tileSize);
        _battle = new GuildWarBattle(_fighters, flags, _muster, _ending, new WarTicks(clock, tickRate));
        _diplomacy = new GuildWarDiplomacy(_matches, roster, _offers, _telling, _ending, time, new WarTicks(clock, tickRate));
        GuildWarRequests requests = new(players, roster, _matches, _diplomacy, new GuildWarSignUps(_telling, time), _wayHome, doors);
        _inbox = new GuildWarInbox(requests, _telling, recruits);
    }

    /// <summary>Gets the number of wars, ended ones with fighters still on the field included.</summary>
    internal int Count => _matches.Count;

    /// <summary>Gets the requests waiting for the tick.</summary>
    public GuildWarInbox Inbox => _inbox;

    /// <summary>Gets the way out of the field.</summary>
    public GuildWarWayHome WayHome => _wayHome;

    /// <summary>Gets the moves to take after the tick.</summary>
    public GuildWarDepartures Departures => _departures;

    /// <summary>Gets the lines to raise after the tick.</summary>
    public GuildWarOffers Offers => _offers;

    /// <summary>Gets the fighters on the field.</summary>
    public GuildWarFighters Fighters => _fighters;

    /// <summary>Gets the gathering of the fighters.</summary>
    public GuildWarMuster Muster => _muster;

    /// <summary>Gets the results of fought wars.</summary>
    public GuildWarResults Results => _results;
}
