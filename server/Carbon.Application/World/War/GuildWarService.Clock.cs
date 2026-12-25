// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Combat.War;
using Carbon.Contracts.Social;
using Carbon.Maps.War;
using Microsoft.Extensions.Logging;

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
                this.Conclude(match);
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
                        this.Conclude(match);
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
                    this.Clear(match, now);
                    continue;
                case GuildWarPhase.None:
                default:
                    break;
            }

            this.SendReturns(match, now);
            if (second && war.Phase != GuildWarPhase.Ended)
            {
                this.Send(match);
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
            if (this.IsReady?.Invoke(call.Members[i].ConnectionId) == false)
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
                _moves.Add(new GuildWarMove(match.War.Id, member.CharacterId, member.ConnectionId, match.War.Arena, side, Home: null));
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
            this.Conclude(match);
            return;
        }

        for (int i = 0; i < _online.Count; i++)
        {
            _ = this.Refuse(_online[i].ConnectionId, GuildWarResult.Busy);
        }

        for (int side = 0; side < 2; side++)
        {
            foreach (Guid characterId in war.SignUps.Of(side))
            {
                if (_roster.TryGetMemberByCharacter(characterId, out GuildWarMember member))
                {
                    _moves.Add(new GuildWarMove(war.Id, characterId, member.ConnectionId, war.Arena, side, Home: null));
                }
            }
        }

        for (int i = 0; i < _surplus.Count; i++)
        {
            if (_roster.TryGetMemberByCharacter(_surplus[i], out GuildWarMember member))
            {
                _ = this.Refuse(member.ConnectionId, GuildWarResult.TeamFull);
            }
        }

        this.Send(match);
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
            this.Conclude(match);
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
                    this.Stand(fighter);
                }
                else if (!fighter.Leaving)
                {
                    this.LeaveLocked(fighter);
                    _ = this.Refuse(fighter.State.Session.ConnectionId, GuildWarResult.TeamFull);
                }
            }
        }

        this.Send(match);
    }

    private void Fight(GuildWarMatch match, ulong now)
    {
        GuildWar war = match.War;
        bool forfeited = war.CountForfeit(Present(match.Sides[0]), Present(match.Sides[1]), now, out int forfeitWinner);
        if (war.Phase == GuildWarPhase.Ended)
        {
            this.Conclude(match);
            return;
        }

        if (forfeitWinner < 0 && now % _tickRate == 0UL)
        {
            this.ForgetReturned(match, now);
        }

        if (forfeited)
        {
            this.Finish(match, forfeitWinner);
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
                    this.Stand(fighter);
                    this.Send(match);
                }
            }
        }

        float reach = GuildWarRules.FlagRadiusTiles * _tileSize;
        for (int flag = 0; flag < GuildWarScoreboard.FlagCount; flag++)
        {
            (int x, int y) = WarfieldLayout.GetFlagTile(war.Arena, flag);
            Vector2 centre = new((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize);
            int owner = war.Board.Owner(flag);
            if (war.Board.StepFlag(flag, this.Standing(match.Sides[0], centre, reach, owner != 0), this.Standing(match.Sides[1], centre, reach, owner != 1), _tickRate))
            {
                this.Send(match);
            }
        }

        war.Board.StepPoints(_tickRate);
        if (war.IsDecided(now))
        {
            this.Finish(match, forfeitWinner);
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
            if (fighter.IsFighting && Vector2.DistanceSquared(_simulation.Entities.GetTransform(fighter.State.Entity).Position, centre) <= reach * reach)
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

    // forfeitWinner: the only side still there, or -1 to let the score decide.
    private void Finish(GuildWarMatch match, int forfeitWinner)
    {
        GuildWar war = match.War;
        long nowMs = _time.GetUtcNow().ToUnixTimeMilliseconds();
        Guid a = war.GuildId(0);
        Guid b = war.GuildId(1);
        if (!war.Finish(forfeitWinner, _today.Tally(a, b, nowMs), _clock.CurrentTick))
        {
            return;
        }

        GuildWarResultRecord result = new(Guid.NewGuid(), a, b, nowMs, war.Board.Score(0), war.Board.Score(1), war.Renown(0), war.Renown(1));
        _today.Add(new GuildWarDayEntry(a, b, nowMs, war.Renown(0), war.Renown(1)));
        _roster.AddRenown(a, war.Renown(0));
        _roster.AddRenown(b, war.Renown(1));
        this.Save(result);
        this.Conclude(match);
    }

    private void Save(GuildWarResultRecord result)
    {
        if (_store is { } store)
        {
            _saves = SaveAfterAsync(_saves, store, result, _logger);
        }
    }

    private static async Task SaveAfterAsync(Task previous, IGuildWarStore store, GuildWarResultRecord result, ILogger? logger)
    {
        await previous.ConfigureAwait(false);
        try
        {
            await store.SaveResultAsync(result).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger?.LogError(ex, "Saving guild war result {WarId} failed; its renown is lost on restart.", result.WarId);
        }
    }

    // What the end of a war does to the field.
    private void Conclude(GuildWarMatch match)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                fighter.DownUntilTick = 0UL;
                this.ClearEffects(fighter.State);
                this.Stop(fighter.State);
                if (side == match.War.Winner)
                {
                    this.Won?.Invoke(fighter.State);
                }
            }
        }

        this.Send(match);
    }

    private void Clear(GuildWarMatch match, ulong now)
    {
        if (match.War.IsOver(now))
        {
            for (int side = 0; side < 2; side++)
            {
                for (int i = 0; i < match.Sides[side].Count; i++)
                {
                    match.Sides[side].Fighters[i]!.Leaving = true;
                }
            }

            this.SendReturns(match, now);
            if (match.War.CanBeForgotten(match.Sides[0].Count + match.Sides[1].Count, now))
            {
                _ = _matches.Remove(match);
            }
        }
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
                    this.LeaveLocked(fighter);
                }
            }
        }
    }

    private void SendReturns(GuildWarMatch match, ulong now)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (fighter.Leaving && now - fighter.ReturnAskedTick >= (ulong)GuildWarRules.ReturnRetrySeconds * _tickRate)
                {
                    this.AskReturn(fighter, now);
                }
            }
        }
    }

    private void AskReturn(WarFighter fighter, ulong now)
    {
        fighter.ReturnAskedTick = now;
        _moves.Add(new GuildWarMove(
            fighter.Match.War.Id,
            fighter.State.SourceCharacter.Id,
            fighter.State.Session.ConnectionId,
            fighter.Match.War.Arena,
            fighter.Side,
            fighter.Home));
    }

    // Both guilds' online members before and after the fight; only the field while it runs.
    private void Send(GuildWarMatch match)
    {
        for (int side = 0; side < 2; side++)
        {
            if (match.War.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting)
            {
                for (int i = 0; i < match.Sides[side].Count; i++)
                {
                    WarFighter fighter = match.Sides[side].Fighters[i]!;
                    this.SendTo(match, side, fighter.State.Session.ConnectionId, fighter, signedUp: true);
                }

                continue;
            }

            _online.Clear();
            _roster.CollectOnline(match.Sides[side].Guild.GuildId, _online);
            for (int i = 0; i < _online.Count; i++)
            {
                WarFighter? fighter = _players.TryGetByConnection(_online[i].ConnectionId, out PlayerState? state) ? state.Bout as WarFighter : null;
                this.SendTo(match, side, _online[i].ConnectionId, fighter, match.War.SignUps.Contains(side, _online[i].CharacterId));
            }
        }
    }

    private void SendTo(GuildWarMatch match, int side, ulong connectionId, WarFighter? fighter, bool signedUp)
    {
        GuildWarSide own = match.Sides[side];
        GuildWarSide enemy = match.Sides[1 - side];
        ulong now = _clock.CurrentTick;
        GuildWar war = match.War;
        bool ended = war.Phase == GuildWarPhase.Ended;
        bool onField = war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting or GuildWarPhase.Ended;
        _outbound.Pending.GuildWarStatuses.Add(new OutboundGuildWarStatus(
            connectionId,
            new GuildWarStatusSnapshot(
                war.Phase,
                war.ResultFor(side),
                enemy.Guild.Name,
                enemy.Guild.Tag,
                side == 1,
                signedUp,
                (byte)Math.Max(0, war.Arena),
                (byte)side,
                (byte)(onField ? own.Count : war.SignUps.Of(side).Count),
                (byte)(onField ? enemy.Count : war.SignUps.Of(1 - side).Count),
                (ushort)Math.Min(war.Board.Score(side), ushort.MaxValue),
                (ushort)Math.Min(war.Board.Score(1 - side), ushort.MaxValue),
                FlagFor(war, 0, side),
                FlagFor(war, 1, side),
                FlagFor(war, 2, side),
                ended || war.PhaseEndTick <= now ? 0U : (uint)((war.PhaseEndTick - now) * 1000UL / _tickRate),
                fighter is null || fighter.DownUntilTick <= now ? 0U : (uint)((fighter.DownUntilTick - now) * 1000UL / _tickRate),
                (ushort)war.Renown(side))));
    }

    private static GuildWarFlagOwner FlagFor(GuildWar war, int flag, int side)
    {
        int owner = war.Board.Owner(flag);
        return owner < 0 ? GuildWarFlagOwner.Neutral : owner == side ? GuildWarFlagOwner.Own : GuildWarFlagOwner.Enemy;
    }
}
