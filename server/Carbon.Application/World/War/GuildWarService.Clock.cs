// Copyright (c) 2026 PPN Systems. All rights reserved.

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
                        _muster.Close(match);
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
            _muster.ForgetReturned(match, now);
        }

        if (forfeited)
        {
            _ending.Finish(match, forfeitWinner);
            return;
        }

        if (forfeitWinner >= 0 && now % _tickRate == 0UL)
        {
            _muster.CallBack(match, 1 - forfeitWinner);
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
