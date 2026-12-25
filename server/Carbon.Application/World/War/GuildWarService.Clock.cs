// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Abstractions.Social;
using Carbon.Combat.War;
using Carbon.Contracts.Social;
using Carbon.Maps.War;

namespace Carbon.Application.World.War;

/// <content>The clocks: phases, flags, respawns, the result and the statuses.</content>
internal sealed partial class GuildWarService
{
    /// <summary>Runs every war one tick. Call under the world lock. Allocation-free while wars are fought.</summary>
    public void TickLocked()
    {
        if (_matches.Count == 0)
        {
            return;
        }

        ulong now = _clock.CurrentTick;
        bool second = now % _tickRate == 0UL;
        for (int i = _matches.Count - 1; i >= 0; i--)
        {
            GuildWarMatch match = _matches[i];
            GuildWar war = match.War;
            if (second && (!_roster.TryGetGuild(war.GuildId(0), out _) || !_roster.TryGetGuild(war.GuildId(1), out _)) && war.Cancel(now))
            {
                _ending.Conclude(match);
            }

            if (second && war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting)
            {
                this.EjectFormerMembers(match);
            }

            switch (war.Phase)
            {
                case GuildWarPhase.Challenged:
                    if (war.Expire(now))
                    {
                        _ending.Conclude(match);
                        this.CoolDown(match);
                    }

                    break;
                case GuildWarPhase.SignUp:
                    if (war.Muster(now))
                    {
                        this.Muster(match);
                    }

                    break;
                case GuildWarPhase.Deploying:
                    this.Start(match, now);
                    break;
                case GuildWarPhase.Fighting:
                    this.Fight(match, now);
                    break;
                case GuildWarPhase.Ended:
                    _wayHome.Clear(match);
                    continue;
                case GuildWarPhase.None:
                default:
                    break;
            }

            _wayHome.AskAgain(match);
            if (second && war.Phase != GuildWarPhase.Ended)
            {
                _telling.Send(match);
            }
        }
    }

    /// <summary>Takes the next list to check for who is free (same thread as the tick).</summary>
    public bool TryTakeRollCall([NotNullWhen(true)] out RollCall? call) => _rollCalls.TryDequeue(out call);

    /// <summary>
    /// Marks who on the list is not free for war. Call outside the world lock: it locks the worlds the players stand in.
    /// </summary>
    public void Check(RollCall call)
    {
        for (int i = 0; i < call.Members.Count; i++)
        {
            if (!_recruits.CanGo(call.Members[i].ConnectionId))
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
                _departures.Add(new GuildWarMove(match.War.Id, member.CharacterId, member.ConnectionId, match.War.Arena, side, Home: null));
            }
        }
    }

    private void Muster(GuildWarMatch match)
    {
        RollCall call = new(match, [], []);
        for (int side = 0; side < 2; side++)
        {
            this.StrikeOffTheAbsent(match, side);
            foreach (Guid characterId in match.War.SignUps.Of(side))
            {
                if (_roster.TryGetMemberByCharacter(characterId, out GuildWarMember member))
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
        _online.Clear(); // Those who are not free, told once the war is on.
        for (int side = 0; side < 2; side++)
        {
            this.StrikeOffTheAbsent(match, side);
            ReadOnlyCollection<Guid> signedUp = war.SignUps.Of(side);
            for (int i = signedUp.Count - 1; i >= 0; i--)
            {
                if (busy.Contains(signedUp[i]) && _roster.TryGetMemberByCharacter(signedUp[i], out GuildWarMember left))
                {
                    _online.Add(left);
                    _ = war.SignUps.StrikeOff(side, signedUp[i]);
                }
            }
        }

        _surplus.Clear();
        if (!war.Deploy(_clock.CurrentTick, _surplus))
        {
            return;
        }

        if (war.Phase == GuildWarPhase.Ended)
        {
            _ending.Conclude(match);
            return;
        }

        for (int i = 0; i < _online.Count; i++)
        {
            _ = _telling.Refuse(_online[i].ConnectionId, GuildWarResult.Busy);
        }

        for (int side = 0; side < 2; side++)
        {
            foreach (Guid characterId in war.SignUps.Of(side))
            {
                if (_roster.TryGetMemberByCharacter(characterId, out GuildWarMember member))
                {
                    _departures.Add(new GuildWarMove(war.Id, characterId, member.ConnectionId, war.Arena, side, Home: null));
                }
            }
        }

        for (int i = 0; i < _surplus.Count; i++)
        {
            if (_roster.TryGetMemberByCharacter(_surplus[i], out GuildWarMember member))
            {
                _ = _telling.Refuse(member.ConnectionId, GuildWarResult.TeamFull);
            }
        }

        _telling.Send(match);
    }

    // Sign-ups that are no longer online or in their guild drop off the list.
    private void StrikeOffTheAbsent(GuildWarMatch match, int side)
    {
        ReadOnlyCollection<Guid> signedUp = match.War.SignUps.Of(side);
        for (int i = signedUp.Count - 1; i >= 0; i--)
        {
            if (!_roster.TryGetMemberByCharacter(signedUp[i], out GuildWarMember member) || !match.Sides[side].IsOwn(member))
            {
                _ = match.War.SignUps.StrikeOff(side, signedUp[i]);
            }
        }
    }

    private void Start(GuildWarMatch match, ulong now)
    {
        if (!match.War.Start(match.Sides[0].Count, match.Sides[1].Count, now, out (int First, int Second) fielded))
        {
            return;
        }

        if (match.War.Phase == GuildWarPhase.Ended)
        {
            _ending.Conclude(match);
            return;
        }

        for (int side = 0; side < 2; side++)
        {
            int keep = side == 0 ? fielded.First : fielded.Second;
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (i < keep)
                {
                    _bodies.Stand(fighter);
                }
                else if (!fighter.Leaving)
                {
                    _wayHome.LeaveLocked(fighter);
                    _ = _telling.Refuse(fighter.State.Session.ConnectionId, GuildWarResult.TeamFull);
                }
            }
        }

        _telling.Send(match);
    }

    private void Fight(GuildWarMatch match, ulong now)
    {
        GuildWar war = match.War;
        bool forfeited = war.CountForfeit(Present(match.Sides[0]), Present(match.Sides[1]), now, out int forfeitWinner);
        if (war.Phase == GuildWarPhase.Ended)
        {
            _ending.Conclude(match);
            return;
        }

        if (forfeitWinner < 0 && now % _tickRate == 0UL)
        {
            this.ForgetReturned(match, now);
        }

        if (forfeited)
        {
            _ending.Finish(match, forfeitWinner);
            return;
        }

        if (forfeitWinner >= 0 && now % _tickRate == 0UL)
        {
            this.CallBack(match, 1 - forfeitWinner);
        }

        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (fighter.DownUntilTick != 0UL && now >= fighter.DownUntilTick)
                {
                    _bodies.Stand(fighter);
                    _telling.Send(match);
                }
            }
        }

        float reach = GuildWarRules.FlagRadiusTiles * _tileSize;
        for (int flag = 0; flag < GuildWarScoreboard.FlagCount; flag++)
        {
            Vector2 centre = WarfieldLayout.GetFlagCentre(war.Arena, flag, _tileSize);
            int owner = war.Board.Owner(flag);
            if (war.Board.StepFlag(flag, this.Standing(match.Sides[0], centre, reach, owner != 0), this.Standing(match.Sides[1], centre, reach, owner != 1), _tickRate))
            {
                _telling.Send(match);
            }
        }

        war.Board.StepPoints(_tickRate);
        if (war.IsDecided(now))
        {
            _ending.Finish(match, forfeitWinner);
        }
    }

    // Fighters on the field who are not on the way out.
    private static int Present(GuildWarSide side)
    {
        int count = 0;
        for (int i = 0; i < side.Count; i++)
        {
            count += side.Fighters[i]!.Leaving ? 0 : 1;
        }

        return count;
    }

    // Back online while both sides stand: they are not called to the field when a side empties later.
    private void ForgetReturned(GuildWarMatch match, ulong now)
    {
        GuildWarTravellers travellers = match.War.Travellers;
        Dictionary<Guid, GuildWarDrop>.Enumerator dropped = travellers.Dropped();
        while (dropped.MoveNext())
        {
            (Guid characterId, GuildWarDrop drop) = dropped.Current;
            if (travellers.HasSettled(drop, now) && _roster.TryGetMemberByCharacter(characterId, out _))
            {
                _ = travellers.Forget(characterId);
            }
        }
    }

    // Whoever of the empty side lost their connection and is back online is taken to the field again.
    private void CallBack(GuildWarMatch match, int side)
    {
        RollCall? call = null;
        Dictionary<Guid, GuildWarDrop>.Enumerator dropped = match.War.Travellers.Dropped();
        while (dropped.MoveNext())
        {
            (Guid characterId, GuildWarDrop drop) = dropped.Current;
            if (drop.Side == side && !match.War.Travellers.IsArriving(characterId) &&
                _roster.TryGetMemberByCharacter(characterId, out GuildWarMember member) && match.Sides[side].IsOwn(member))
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

    // A fighter who steps up to take a flag gives up their protection (ADR-124 D3).
    private int Standing(GuildWarSide side, Vector2 centre, float reach, bool taking)
    {
        int count = 0;
        for (int i = 0; i < side.Count; i++)
        {
            WarFighter fighter = side.Fighters[i]!;
            if (fighter.IsFighting && _bodies.IsWithin(fighter.State, centre, reach))
            {
                count++;
                if (taking)
                {
                    _protection.EndLocked(fighter.State);
                }
            }
        }

        return count;
    }

    private void EjectFormerMembers(GuildWarMatch match)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (!fighter.Leaving &&
                    (!_roster.TryGetMember(fighter.State.Session.ConnectionId, out GuildWarMember member) ||
                    !match.Sides[side].IsOwn(member)))
                {
                    _wayHome.LeaveLocked(fighter);
                }
            }
        }
    }
}
