// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Primitives.Time;

namespace Carbon.Combat.War;

/// <summary>
/// The life of one guild war (ADR-097). It knows guild and character ids, ticks and counts passed in. Every change is a
/// method that answers whether it was possible. Sides are 0 the challenger and 1 the challenged.
/// </summary>
public sealed class GuildWar
{
    private readonly Guid _challenger;
    private readonly Guid _challenged;
    private readonly ushort _tickRate;
    private readonly int[] _renown = new int[2];

    /// <summary>Declares a war: the challenged guild has <see cref="GuildWarRules.ChallengeSeconds"/> to answer.</summary>
    public GuildWar(uint id, Guid challenger, Guid challenged, ulong now, ushort tickRate)
    {
        ArgumentOutOfRangeException.ThrowIfZero(tickRate);
        this.Id = id;
        _challenger = challenger;
        _challenged = challenged;
        _tickRate = tickRate;
        this.Phase = GuildWarPhase.Challenged;
        this.PhaseEndTick = this.After(now, GuildWarRules.ChallengeSeconds);
        this.SignUps = new GuildWarSignUpSheet(this);
        this.Travellers = new GuildWarTravellers(this, tickRate);
    }
    /// <summary>Gets the war id (never 0).</summary>
    public uint Id { get; }

    /// <summary>Gets where the war stands.</summary>
    public GuildWarPhase Phase { get; private set; }

    /// <summary>Gets the tick the current phase ends.</summary>
    public ulong PhaseEndTick { get; private set; }

    /// <summary>Gets the battlefield, taken when the challenge is accepted; -1 before that.</summary>
    public int Arena { get; private set; } = -1;

    /// <summary>Gets the score and flags.</summary>
    public GuildWarScoreboard Board { get; } = new();

    /// <summary>Gets who signed up.</summary>
    public GuildWarSignUpSheet SignUps { get; }

    /// <summary>Gets who is on the way to the field and who dropped off it.</summary>
    public GuildWarTravellers Travellers { get; }

    /// <summary>Gets whether the sign-up list is out for the check of who is free.</summary>
    public bool IsMustering { get; private set; }

    /// <summary>Gets the tick an empty side loses the war; 0 while both sides are there.</summary>
    public ulong ForfeitTick { get; private set; }

    /// <summary>Gets how an ended war ended when neither side won: cancelled, declined, expired or draw.</summary>
    public GuildWarResult Outcome { get; private set; }

    /// <summary>Gets the winning side, or -1.</summary>
    public int Winner { get; private set; } = -1;

    /// <summary>Gets the renown the war gave a side.</summary>
    public int Renown(int side) => _renown[side];

    /// <summary>Gets the guild of a side.</summary>
    public Guid GuildId(int side) => side == 0 ? _challenger : _challenged;

    /// <summary>Gets the side of a guild, or -1.</summary>
    public int SideOf(Guid guildId) => guildId == _challenger ? 0 : guildId == _challenged ? 1 : -1;

    /// <summary>Gets whether this is the open war of a guild; a guild has at most one.</summary>
    public bool IsOpenFor(Guid guildId) => this.Phase != GuildWarPhase.Ended && this.SideOf(guildId) >= 0;

    /// <summary>Gets how the war ended as one side sees it; <see cref="GuildWarResult.None"/> while it goes on.</summary>
    public GuildWarResult ResultFor(int side) =>
        this.Phase != GuildWarPhase.Ended ? GuildWarResult.None
            : this.Outcome != GuildWarResult.Draw || this.Winner < 0 ? this.Outcome
            : this.Winner == side ? GuildWarResult.Victory : GuildWarResult.Defeat;

    /// <summary>The challenge is accepted: the war takes an arena and opens the sign-up.</summary>
    public bool Accept(int arena, ulong now)
    {
        if (this.Phase != GuildWarPhase.Challenged || arena < 0)
        {
            return false;
        }

        this.Arena = arena;
        this.Phase = GuildWarPhase.SignUp;
        this.PhaseEndTick = this.After(now, GuildWarRules.SignUpSeconds);
        return true;
    }

    /// <summary>The challenged guild says no.</summary>
    public bool Decline(ulong now) => this.EndChallenge(GuildWarResult.Declined, now);
    /// <summary>The challengers take their challenge back.</summary>
    public bool Withdraw(ulong now) => this.EndChallenge(GuildWarResult.Cancelled, now);
    /// <summary>Nobody answered in time.</summary>
    public bool Expire(ulong now) => now >= this.PhaseEndTick && this.EndChallenge(GuildWarResult.Expired, now);

    /// <summary>The war is called off: a guild is gone, or nobody is left on the field.</summary>
    public bool Cancel(ulong now) => this.Phase != GuildWarPhase.Ended && this.End(GuildWarResult.Cancelled, now);

    /// <summary>The sign-up has closed: the list goes out for the check of who is free, once.</summary>
    public bool Muster(ulong now)
    {
        if (this.Phase != GuildWarPhase.SignUp || this.IsMustering || now < this.PhaseEndTick)
        {
            return false;
        }

        this.IsMustering = true;
        return true;
    }

    /// <summary>
    /// The list is checked: the fielded sign-ups are on their way, or the war ends when a side has too few. Those left
    /// over are struck off and added to <paramref name="surplus"/>.
    /// </summary>
    public bool Deploy(ulong now, List<Guid> surplus)
    {
        ArgumentNullException.ThrowIfNull(surplus);
        if (this.Phase != GuildWarPhase.SignUp || !this.IsMustering)
        {
            return false;
        }

        (int first, int second) = GuildWarRules.FieldedSizes(this.SignUps.Of(0).Count, this.SignUps.Of(1).Count);
        if (first == 0)
        {
            return this.End(GuildWarResult.NotEnough, now);
        }

        this.Phase = GuildWarPhase.Deploying;
        this.PhaseEndTick = this.After(now, GuildWarRules.DeploySeconds);
        for (int side = 0; side < 2; side++)
        {
            this.SignUps.Field(side, side == 0 ? first : second, this.Travellers, surplus);
        }

        return true;
    }

    /// <summary>
    /// The wait in the camps is over: the fight begins with the fighters who are there, or the war ends when a side has
    /// too few. <paramref name="fielded"/> gets how many of each side fight.
    /// </summary>
    public bool Start(int firstThere, int secondThere, ulong now, out (int First, int Second) fielded)
    {
        fielded = (0, 0);
        if (this.Phase != GuildWarPhase.Deploying || now < this.PhaseEndTick)
        {
            return false;
        }

        fielded = GuildWarRules.FieldedSizes(firstThere, secondThere);
        if (fielded.First == 0)
        {
            return this.End(GuildWarResult.NotEnough, now);
        }

        this.Travellers.Abandon();
        this.Phase = GuildWarPhase.Fighting;
        this.PhaseEndTick = this.After(now, GuildWarRules.FightSeconds);
        return true;
    }

    /// <summary>
    /// Counts who is on the field: a side with nobody there starts the forfeit countdown, both sides empty call the war
    /// off. <paramref name="loneSide"/> gets the only side still there, or -1.
    /// </summary>
    /// <returns><see langword="true"/> when the lone side has won by forfeit.</returns>
    public bool CountForfeit(int firstThere, int secondThere, ulong now, out int loneSide)
    {
        loneSide = -1;
        if (this.Phase != GuildWarPhase.Fighting)
        {
            return false;
        }

        if (firstThere == 0 && secondThere == 0)
        {
            _ = this.Cancel(now);
            return false;
        }

        loneSide = firstThere == 0 ? 1 : secondThere == 0 ? 0 : -1;
        if (loneSide < 0)
        {
            this.ForfeitTick = 0UL;
        }
        else if (this.ForfeitTick == 0UL)
        {
            this.ForfeitTick = this.After(now, GuildWarRules.ForfeitSeconds);
        }
        else
        {
            return now >= this.ForfeitTick;
        }

        return false;
    }

    /// <summary>Gets whether the score or the clock has decided the fight.</summary>
    public bool IsDecided(ulong now) => this.Phase == GuildWarPhase.Fighting && (this.Board.IsDecided || now >= this.PhaseEndTick);

    /// <summary>
    /// The fight is over: names the winner and the renown of both sides. <paramref name="forfeitWinner"/> is the only side
    /// still there, or -1 to let the score decide: a side that is not there wins neither by score nor by the clock.
    /// </summary>
    public bool Finish(int forfeitWinner, GuildWarDayTally today, ulong now)
    {
        if (this.Phase != GuildWarPhase.Fighting)
        {
            return false;
        }

        int winner = forfeitWinner >= 0 ? forfeitWinner : this.Board.Leader;
        int lead = winner == 0 ? 1 : winner == 1 ? -1 : 0;
        _renown[0] = GuildWarRules.Renown(lead, -lead, today.FirstScored, today.HaveMet);
        _renown[1] = GuildWarRules.Renown(-lead, lead, today.SecondScored, today.HaveMet);
        this.Winner = winner;
        return this.End(GuildWarResult.Draw, now);
    }

    /// <summary>Gets whether the result has been shown long enough for the fighters to go home.</summary>
    public bool IsOver(ulong now) => this.Phase == GuildWarPhase.Ended && now >= this.PhaseEndTick;

    /// <summary>Gets whether an ended war can be dropped: nobody on the field or on the way, or the wait has run out.</summary>
    public bool CanBeForgotten(int onField, ulong now) =>
        this.IsOver(now) && onField == 0 &&
        (this.Travellers.ArrivingCount == 0 || now >= this.After(this.PhaseEndTick, GuildWarRules.ArrivalWaitSeconds));

    private bool EndChallenge(GuildWarResult outcome, ulong now) =>
        this.Phase == GuildWarPhase.Challenged && this.End(outcome, now);

    private bool End(GuildWarResult outcome, ulong now)
    {
        this.Phase = GuildWarPhase.Ended;
        this.Outcome = outcome;
        this.PhaseEndTick = this.After(now, GuildWarRules.ResultSeconds);
        return true;
    }

    private ulong After(ulong now, int seconds) => now + SimulationTicks.Whole((ulong)seconds, _tickRate);
}
