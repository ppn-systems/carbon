// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Matches;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War;

/// <summary>
/// What players are told of guild wars: the status of a war and the refusal of a request. Only used under the war world's
/// lock; what it writes leaves the world after the tick. Allocation-free.
/// </summary>
/// <param name="outbound">Takes the statuses.</param>
/// <param name="roster">Who of the two guilds is online.</param>
/// <param name="players">The players standing in this world.</param>
/// <param name="ticks">Time left is counted from here.</param>
internal sealed class GuildWarTelling(OutboundTickBuffer outbound, IGuildWarRoster roster, PlayerRegistry players, WorldTicks ticks)
{
    private readonly List<GuildWarMember> _online = new(64);

    /// <summary>Tells one player why not, as an empty status; answers the refusal.</summary>
    public GuildWarResult Refuse(ulong connectionId, GuildWarResult result)
    {
        outbound.Pending.GuildWarStatuses.Add(new OutboundGuildWarStatus(
            connectionId,
            new GuildWarStatusSnapshot(GuildWarPhase.None, result, string.Empty, string.Empty, false, false, 0, 0, 0, 0, 0, 0,
                GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral, 0U, 0U, 0)));
        return result;
    }

    /// <summary>Tells a war: both guilds' online members before and after the fight, only the field while it runs.</summary>
    public void Send(GuildWarMatch match)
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
            roster.CollectOnline(match.Sides[side].Guild.GuildId, _online);
            for (int i = 0; i < _online.Count; i++)
            {
                WarFighter? fighter = players.TryGetByConnection(_online[i].ConnectionId, out PlayerState? state) ? state.Bout as WarFighter : null;
                this.SendTo(match, side, _online[i].ConnectionId, fighter, match.War.SignUps.Contains(side, _online[i].CharacterId));
            }
        }
    }

    private void SendTo(GuildWarMatch match, int side, ulong connectionId, WarFighter? fighter, bool signedUp)
    {
        GuildWarSide own = match.Sides[side];
        GuildWarSide enemy = match.Sides[1 - side];
        ulong now = ticks.Now;
        GuildWar war = match.War;
        bool ended = war.Phase == GuildWarPhase.Ended;
        bool onField = war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting or GuildWarPhase.Ended;
        outbound.Pending.GuildWarStatuses.Add(new OutboundGuildWarStatus(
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
                ended || war.PhaseEndTick <= now ? 0U : (uint)((war.PhaseEndTick - now) * 1000UL / ticks.Rate),
                fighter is null || fighter.DownUntilTick <= now ? 0U : (uint)((fighter.DownUntilTick - now) * 1000UL / ticks.Rate),
                (ushort)war.Renown(side))));
    }

    private static GuildWarFlagOwner FlagFor(GuildWar war, int flag, int side)
    {
        int owner = war.Board.Owner(flag);
        return owner < 0 ? GuildWarFlagOwner.Neutral : owner == side ? GuildWarFlagOwner.Own : GuildWarFlagOwner.Enemy;
    }
}
