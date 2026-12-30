// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Application.World.War.Matches;

namespace Carbon.Application.World.War;

/// <summary>
/// Scheduled guild wars (ADR-097): the parts that run them, put together. It lives in the battlefield world: commands are
/// drained and clocks run on that world's tick, under its lock. Players of other worlds are only named there; the moves in
/// and out are queued and run after the tick.
/// </summary>
internal sealed class GuildWarService
{
    /// <summary>Puts a complete war together.</summary>
    /// <param name="ground">The battlefield world.</param>
    /// <param name="roster">The guilds.</param>
    /// <param name="results">The fought wars.</param>
    /// <param name="time">The pause of a pair and the join wait run on it.</param>
    /// <param name="recruits">What is asked about players of other worlds.</param>
    /// <param name="won">Hears a fighter on the winning side (ADR-108).</param>
    /// <param name="doors">While closed, no war is declared or joined.</param>
    public GuildWarService(
        WarGround ground,
        IGuildWarRoster roster,
        GuildWarResults results,
        TimeProvider time,
        WarRecruits recruits,
        Action<PlayerState> won,
        ShutdownDoors doors)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(won);
        WorldTicks ticks = ground.Ticks;
        this.Results = results ?? throw new ArgumentNullException(nameof(results));
        this.Matches = new GuildWarMatches(ticks);
        this.Departures = new GuildWarDepartures();
        this.Offers = new GuildWarOffers(roster);
        this.WayHome = new GuildWarWayHome(this.Matches, this.Departures, ticks);
        WarBodies bodies = new(ground.Simulation, ground.StatusEffects, ground.Protection, ground.TileSize);
        GuildWarTelling telling = new(ground.Outbound, roster, ground.Players, ticks);
        GuildWarEnding ending = new(bodies, telling, results, ticks, won);
        this.Muster = new GuildWarMuster(roster, this.Departures, telling, ending, recruits, ticks);
        this.Fighters = new GuildWarFighters(this.Matches, bodies, telling, roster, this.WayHome, ground.Protection, ticks);
        GuildWarDiplomacy diplomacy = new(this.Matches, roster, this.Offers, telling, ending, time, ticks);
        GuildWarRequests requests = new(ground.Players, roster, this.Matches, diplomacy, new GuildWarSignUps(telling, time), this.WayHome, doors);
        this.Inbox = new GuildWarInbox(requests, telling, recruits);
        GuildWarFlags flags = new(bodies, ground.Protection, telling, ground.TileSize);
        GuildWarPhases phases = new(
            diplomacy,
            this.Muster,
            new GuildWarKickoff(bodies, this.WayHome, telling, ending, ticks),
            new GuildWarBattle(this.Fighters, flags, this.Muster, ending, ticks),
            this.WayHome,
            ticks);
        this.Round = new GuildWarRound(
            this.Matches, new GuildWarStanding(roster, this.Fighters, ending, ticks), phases, this.WayHome, telling, ticks);
    }

    /// <summary>Gets the wars, ended ones with fighters still on the field included.</summary>
    public GuildWarMatches Matches { get; }

    /// <summary>Gets the requests waiting for the tick.</summary>
    public GuildWarInbox Inbox { get; }

    /// <summary>Gets what runs the tick.</summary>
    public GuildWarRound Round { get; }

    /// <summary>Gets the fighters on the field.</summary>
    public GuildWarFighters Fighters { get; }

    /// <summary>Gets the gathering of the fighters.</summary>
    public GuildWarMuster Muster { get; }

    /// <summary>Gets the way out of the field.</summary>
    public GuildWarWayHome WayHome { get; }

    /// <summary>Gets the moves to take after the tick.</summary>
    public GuildWarDepartures Departures { get; }

    /// <summary>Gets the lines to raise after the tick.</summary>
    public GuildWarOffers Offers { get; }

    /// <summary>Gets the results of fought wars.</summary>
    public GuildWarResults Results { get; }
}
