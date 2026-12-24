// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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

        ulong now = _tick();
        bool second = now % _tickRate == 0UL;
        for (int i = _matches.Count - 1; i >= 0; i--)
        {
            GuildWarMatch match = _matches[i];
            if (match.Phase != GuildWarPhase.Ended && second &&
                (!_roster.TryGetGuild(match.Sides[0].Guild.GuildId, out _) || !_roster.TryGetGuild(match.Sides[1].Guild.GuildId, out _)))
            {
                this.End(match, GuildWarResult.Cancelled);
            }

            if (second && match.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting)
            {
                this.EjectFormerMembers(match);
            }

            switch (match.Phase)
            {
                case GuildWarPhase.Challenged:
                    if (now >= match.PhaseEndTick)
                    {
                        this.End(match, GuildWarResult.Expired);
                    }

                    break;
                case GuildWarPhase.SignUp:
                    if (now >= match.PhaseEndTick)
                    {
                        this.Deploy(match, now);
                    }

                    break;
                case GuildWarPhase.Deploying:
                    if (now >= match.PhaseEndTick)
                    {
                        this.Start(match, now);
                    }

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
            if (second && match.Phase != GuildWarPhase.Ended)
            {
                this.Send(match);
            }
        }
    }

    private void Deploy(GuildWarMatch match, ulong now)
    {
        int first = this.CountPresent(match.Sides[0]);
        int second = this.CountPresent(match.Sides[1]);
        (int a, int b) = GuildWarRules.FieldedSizes(first, second);
        if (a == 0)
        {
            this.End(match, GuildWarResult.NotEnough);
            return;
        }

        match.Phase = GuildWarPhase.Deploying;
        match.PhaseEndTick = now + ((ulong)GuildWarRules.DeploySeconds * _tickRate);
        for (int side = 0; side < 2; side++)
        {
            int left = side == 0 ? a : b;
            for (int i = 0; i < match.Sides[side].SignedUp.Count && left > 0; i++)
            {
                Guid characterId = match.Sides[side].SignedUp[i];
                if (_roster.TryGetMemberByCharacter(characterId, out GuildWarMember member) && member.GuildId == match.Sides[side].Guild.GuildId)
                {
                    match.Arriving[characterId] = side;
                    _moves.Add(new GuildWarMove(match.Id, characterId, member.ConnectionId, match.Arena, side, Home: null));
                    left--;
                }
            }
        }

        this.Send(match);
    }

    // Sign-ups that are still online and in their guild; the others drop off the list.
    private int CountPresent(GuildWarSide side)
    {
        for (int i = side.SignedUp.Count - 1; i >= 0; i--)
        {
            if (!_roster.TryGetMemberByCharacter(side.SignedUp[i], out GuildWarMember member) || member.GuildId != side.Guild.GuildId)
            {
                side.SignedUp.RemoveAt(i);
            }
        }

        return side.SignedUp.Count;
    }

    private void Start(GuildWarMatch match, ulong now)
    {
        (int a, int b) = GuildWarRules.FieldedSizes(match.Sides[0].Count, match.Sides[1].Count);
        if (a == 0)
        {
            this.End(match, GuildWarResult.NotEnough);
            return;
        }

        match.Arriving.Clear();
        match.Phase = GuildWarPhase.Fighting;
        match.PhaseEndTick = now + ((ulong)GuildWarRules.FightSeconds * _tickRate);
        for (int side = 0; side < 2; side++)
        {
            int keep = side == 0 ? a : b;
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (i < keep)
                {
                    this.Stand(fighter);
                }
                else
                {
                    this.LeaveLocked(fighter);
                }
            }
        }

        this.Send(match);
    }

    private void Fight(GuildWarMatch match, ulong now)
    {
        if (match.Sides[0].Count == 0 && match.Sides[1].Count == 0)
        {
            this.End(match, GuildWarResult.Cancelled);
            return;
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
            (int x, int y) = WarfieldLayout.GetFlagTile(match.Arena, flag);
            Vector2 centre = new((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize);
            int owner = match.Board.Owner(flag);
            if (match.Board.StepFlag(flag, this.Standing(match.Sides[0], centre, reach, owner != 0), this.Standing(match.Sides[1], centre, reach, owner != 1), _tickRate))
            {
                this.Send(match);
            }
        }

        match.Board.StepPoints(_tickRate);
        if (match.Board.IsDecided || now >= match.PhaseEndTick)
        {
            this.Finish(match);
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

    private void Finish(GuildWarMatch match)
    {
        int first = match.Board.Score(0);
        int second = match.Board.Score(1);
        long nowMs = _time.GetUtcNow().ToUnixTimeMilliseconds();
        long dayStart = nowMs - (nowMs % 86_400_000L);
        _ = _results.RemoveAll(r => r.EndedUnixMs < dayStart);
        Guid a = match.Sides[0].Guild.GuildId;
        Guid b = match.Sides[1].Guild.GuildId;
        bool met = false;
        int scoredA = 0;
        int scoredB = 0;
        foreach (GuildWarResultRecord r in _results)
        {
            met |= ((r.FirstGuildId == a && r.SecondGuildId == b) || (r.FirstGuildId == b && r.SecondGuildId == a)) &&
                (r.FirstRenown > 0 || r.SecondRenown > 0);
            scoredA += (r.FirstGuildId == a && r.FirstRenown > 0) || (r.SecondGuildId == a && r.SecondRenown > 0) ? 1 : 0;
            scoredB += (r.FirstGuildId == b && r.FirstRenown > 0) || (r.SecondGuildId == b && r.SecondRenown > 0) ? 1 : 0;
        }

        match.Renown[0] = GuildWarRules.Renown(first, second, scoredA, met);
        match.Renown[1] = GuildWarRules.Renown(second, first, scoredB, met);
        GuildWarResultRecord result = new(Guid.NewGuid(), a, b, nowMs, first, second, match.Renown[0], match.Renown[1]);
        _results.Add(result);
        _roster.AddRenown(a, match.Renown[0]);
        _roster.AddRenown(b, match.Renown[1]);
        this.Save(result);
        match.Winner = first > second ? 0 : second > first ? 1 : -1;
        this.End(match, GuildWarResult.Draw);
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

    private void End(GuildWarMatch match, GuildWarResult outcome)
    {
        match.Phase = GuildWarPhase.Ended;
        match.Outcome = outcome;
        match.PhaseEndTick = _tick() + ((ulong)GuildWarRules.ResultSeconds * _tickRate);
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                fighter.DownUntilTick = 0UL;
                this.ClearEffects(fighter.State);
                this.Stop(fighter.State);
                if (side == match.Winner)
                {
                    this.Won?.Invoke(fighter.State);
                }
            }
        }

        this.Send(match);
    }

    private void Clear(GuildWarMatch match, ulong now)
    {
        if (now >= match.PhaseEndTick)
        {
            for (int side = 0; side < 2; side++)
            {
                for (int i = 0; i < match.Sides[side].Count; i++)
                {
                    match.Sides[side].Fighters[i]!.Leaving = true;
                }
            }

            this.SendReturns(match, now);
            if (match.Sides[0].Count == 0 && match.Sides[1].Count == 0 && (match.Arriving.Count == 0 || now >= match.PhaseEndTick + (60UL * _tickRate)))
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
                    member.GuildId != match.Sides[side].Guild.GuildId))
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
                if (fighter.Leaving && now - fighter.ReturnAskedTick >= (ulong)ReturnRetrySeconds * _tickRate)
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
            fighter.Match.Id,
            fighter.State.SourceCharacter.Id,
            fighter.State.Session.ConnectionId,
            fighter.Match.Arena,
            fighter.Side,
            fighter.Home));
    }

    // Both guilds' online members before and after the fight; only the field while it runs.
    private void Send(GuildWarMatch match)
    {
        for (int side = 0; side < 2; side++)
        {
            if (match.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting)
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
                this.SendTo(match, side, _online[i].ConnectionId, fighter, match.Sides[side].SignedUp.Contains(_online[i].CharacterId));
            }
        }
    }

    private void SendTo(GuildWarMatch match, int side, ulong connectionId, WarFighter? fighter, bool signedUp)
    {
        GuildWarSide own = match.Sides[side];
        GuildWarSide enemy = match.Sides[1 - side];
        ulong now = _tick();
        bool ended = match.Phase == GuildWarPhase.Ended;
        bool onField = match.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting or GuildWarPhase.Ended;
        GuildWarResult result = !ended ? GuildWarResult.None
            : match.Outcome != GuildWarResult.Draw || match.Winner < 0 ? match.Outcome
            : match.Winner == side ? GuildWarResult.Victory : GuildWarResult.Defeat;
        _outbound.Pending.GuildWarStatuses.Add(new OutboundGuildWarStatus(
            connectionId,
            new GuildWarStatusSnapshot(
                match.Phase,
                result,
                enemy.Guild.Name,
                enemy.Guild.Tag,
                side == 1,
                signedUp,
                (byte)Math.Max(0, match.Arena),
                (byte)side,
                (byte)(onField ? own.Count : own.SignedUp.Count),
                (byte)(onField ? enemy.Count : enemy.SignedUp.Count),
                (ushort)Math.Min(match.Board.Score(side), ushort.MaxValue),
                (ushort)Math.Min(match.Board.Score(1 - side), ushort.MaxValue),
                FlagFor(match, 0, side),
                FlagFor(match, 1, side),
                FlagFor(match, 2, side),
                ended || match.PhaseEndTick <= now ? 0U : (uint)((match.PhaseEndTick - now) * 1000UL / _tickRate),
                fighter is null || fighter.DownUntilTick <= now ? 0U : (uint)((fighter.DownUntilTick - now) * 1000UL / _tickRate),
                (ushort)match.Renown[side])));
    }

    private static GuildWarFlagOwner FlagFor(GuildWarMatch match, int flag, int side)
    {
        int owner = match.Board.Owner(flag);
        return owner < 0 ? GuildWarFlagOwner.Neutral : owner == side ? GuildWarFlagOwner.Own : GuildWarFlagOwner.Enemy;
    }
}
