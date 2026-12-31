// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Matches;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Diplomacy;

/// <summary>
/// Gathers the fighters of a war: checks who of the list is free, deploys them, and calls dropped fighters back. Only
/// used under the war world's lock, except <see cref="Check"/>, which locks the worlds the players stand in.
/// </summary>
/// <param name="roster">Who is online, and in which guild.</param>
/// <param name="departures">Takes the moves to the field.</param>
/// <param name="telling">Tells those who do not go.</param>
/// <param name="ending">Ends a war that has too few fighters.</param>
/// <param name="recruits">Who can be taken now; asked off the lock.</param>
/// <param name="ticks">The current tick.</param>
internal sealed class GuildWarMuster(
    IGuildWarRoster roster, GuildWarDepartures departures, GuildWarTelling telling, GuildWarEnding ending, WarRecruits recruits, WorldTicks ticks)
{
    private readonly Queue<RollCall> _rollCalls = new();
    private readonly List<GuildWarMember> _unready = new(64);
    private readonly List<Guid> _surplus = new(GuildWarRules.MaxPerSide * 2);

    /// <summary>Takes the next list to check for who is free (same thread as the tick).</summary>
    public bool TryTakeRollCall([NotNullWhen(true)] out RollCall? call) => _rollCalls.TryDequeue(out call);

    /// <summary>
    /// Marks who on the list is not free for war. Call outside the world lock: it locks the worlds the players stand in.
    /// </summary>
    public void Check(RollCall call)
    {
        for (int i = 0; i < call.Members.Count; i++)
        {
            if (!recruits.CanGo(call.Members[i].ConnectionId))
            {
                _ = call.Busy.Add(call.Members[i].CharacterId);
            }
        }
    }

    /// <summary>Acts on a checked list: deploys a war whose sign-up closed, or takes dropped fighters back. Call under the world lock.</summary>
    public void AnswerLocked(RollCall call)
    {
        GuildWarMatch match = call.Match;
        if (match.War.Phase == GuildWarPhase.SignUp)
        {
            this.Deploy(match, call.Busy);
            return;
        }

        for (int i = 0; i < call.Members.Count; i++)
        {
            GuildWarMember member = call.Members[i];
            if (!call.Busy.Contains(member.CharacterId) && match.War.Travellers.CallBack(member.CharacterId, out int side))
            {
                departures.Add(new GuildWarMove(match.War.Id, member.CharacterId, member.ConnectionId, match.War.Arena, side, Home: null));
            }
        }
    }

    /// <summary>The sign-up of a war has closed: its list goes out to be checked for who is free.</summary>
    public void Close(GuildWarMatch match)
    {
        RollCall call = new(match, [], []);
        for (int side = 0; side < 2; side++)
        {
            this.StrikeOffTheAbsent(match, side);
            foreach (Guid characterId in match.War.SignUps.Of(side))
            {
                if (roster.TryGetMemberByCharacter(characterId, out GuildWarMember member))
                {
                    call.Members.Add(member);
                }
            }
        }

        _rollCalls.Enqueue(call);
    }

    private void Deploy(GuildWarMatch match, HashSet<Guid> busy)
    {
        GuildWar war = match.War;
        _unready.Clear(); // Those who are not free, told once the war is on.
        for (int side = 0; side < 2; side++)
        {
            this.StrikeOffTheAbsent(match, side);
            ReadOnlyCollection<Guid> signedUp = war.SignUps.Of(side);
            for (int i = signedUp.Count - 1; i >= 0; i--)
            {
                if (busy.Contains(signedUp[i]) && roster.TryGetMemberByCharacter(signedUp[i], out GuildWarMember left))
                {
                    _unready.Add(left);
                    _ = war.SignUps.StrikeOff(side, signedUp[i]);
                }
            }
        }

        _surplus.Clear();
        if (!war.Deploy(ticks.Now, _surplus))
        {
            return;
        }

        if (war.Phase == GuildWarPhase.Ended)
        {
            ending.Conclude(match);
            return;
        }

        for (int i = 0; i < _unready.Count; i++)
        {
            _ = telling.Refuse(_unready[i].ConnectionId, GuildWarResult.Busy);
        }

        for (int side = 0; side < 2; side++)
        {
            foreach (Guid characterId in war.SignUps.Of(side))
            {
                if (roster.TryGetMemberByCharacter(characterId, out GuildWarMember member))
                {
                    departures.Add(new GuildWarMove(war.Id, characterId, member.ConnectionId, war.Arena, side, Home: null));
                }
                else
                {
                    _ = war.Travellers.GiveUp(characterId); // Left since the list was struck: nobody moves them.
                }
            }
        }

        for (int i = 0; i < _surplus.Count; i++)
        {
            if (roster.TryGetMemberByCharacter(_surplus[i], out GuildWarMember member))
            {
                _ = telling.Refuse(member.ConnectionId, GuildWarResult.TeamFull);
            }
        }

        telling.Send(match);
    }

    // Sign-ups that are no longer online or in their guild drop off the list.
    private void StrikeOffTheAbsent(GuildWarMatch match, int side)
    {
        ReadOnlyCollection<Guid> signedUp = match.War.SignUps.Of(side);
        for (int i = signedUp.Count - 1; i >= 0; i--)
        {
            if (!roster.TryGetMemberByCharacter(signedUp[i], out GuildWarMember member) || !match.Sides[side].IsOwn(member))
            {
                _ = match.War.SignUps.StrikeOff(side, signedUp[i]);
            }
        }
    }

    // Back online while both sides stand: they are not called to the field when a side empties later.
    public void ForgetReturned(GuildWarMatch match, ulong now)
    {
        GuildWarTravellers travellers = match.War.Travellers;
        Dictionary<Guid, GuildWarDrop>.Enumerator dropped = travellers.Dropped();
        while (dropped.MoveNext())
        {
            (Guid characterId, GuildWarDrop drop) = dropped.Current;
            if (travellers.HasSettled(drop, now) && roster.TryGetMemberByCharacter(characterId, out _))
            {
                _ = travellers.Forget(characterId);
            }
        }
    }

    // Whoever of the empty side lost their connection and is back online is taken to the field again.
    public void CallBack(GuildWarMatch match, int side)
    {
        RollCall? call = null;
        Dictionary<Guid, GuildWarDrop>.Enumerator dropped = match.War.Travellers.Dropped();
        while (dropped.MoveNext())
        {
            (Guid characterId, GuildWarDrop drop) = dropped.Current;
            if (drop.Side == side && !match.War.Travellers.IsArriving(characterId) &&
                roster.TryGetMemberByCharacter(characterId, out GuildWarMember member) && match.Sides[side].IsOwn(member))
            {
                call ??= new(match, [], []);
                call.Members.Add(member);
            }
        }

        if (call is not null)
        {
            _rollCalls.Enqueue(call);
        }
    }

    /// <summary>Members to check off the world lock for whether they are free; <paramref name="Busy"/> gets those who are not.</summary>
    internal sealed record RollCall(GuildWarMatch Match, List<GuildWarMember> Members, HashSet<Guid> Busy);
}
