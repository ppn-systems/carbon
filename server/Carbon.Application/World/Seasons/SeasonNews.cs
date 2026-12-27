// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Seasons;

namespace Carbon.Application.World.Seasons;

/// <summary>
/// Who is told what runs, and when (ADR-109 D6): each player once per change, and nothing new to someone who moved between
/// worlds. A second with nothing new allocates nothing. Call under the world lock.
/// </summary>
internal sealed class SeasonNews(SeasonNow now, PlayerRegistry players, SeasonSwitch seasonSwitch, OutboundTickBuffer outbound)
{
    private static readonly string[][] s_args = Array.ConvertAll(
        Enum.GetValues<SeasonKind>(), static season => new[] { SeasonCodes.Of(season) });

    /// <summary>Brings every player who knows their world up to date.</summary>
    public void UpdateLocked(SeasonKind season, long endsAt, ulong tick)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            // A client that does not know its world yet is told by ShowLocked.
            PlayerState state = pair.Value;
            if (state.KnowsWorld && state.ToldSeason != (int)season)
            {
                this.TellLocked(state, season, endsAt, tick);
            }
        }
    }

    /// <summary>The player's client knows the world from now on: tells it what runs.</summary>
    public void ShowLocked(PlayerState state, ulong tick)
    {
        SeasonKind season = now.Current(out long endsAt);
        this.TellLocked(state, season, endsAt, tick);
    }

    private void TellLocked(PlayerState state, SeasonKind season, long endsAt, ulong tick)
    {
        // A player who has just entered a world where nothing runs still needs no packet.
        bool fresh = state.ToldSeason < 0;
        state.ToldSeason = (int)season;
        ulong connectionId = state.Session.ConnectionId;
        Guid character = state.SourceCharacter.Id;
        bool known = seasonSwitch.Told.TryGetValue(character, out (ulong ConnectionId, SeasonKind Season) told) &&
            told.ConnectionId == connectionId;
        if (!fresh || season != SeasonKind.None || (known && told.Season != SeasonKind.None))
        {
            outbound.Pending.SeasonStatuses.Add(new OutboundSeasonStatus(connectionId, season, endsAt));
        }

        if (known && told.Season == season)
        {
            return;
        }

        seasonSwitch.Told[character] = (connectionId, season);
        if (season != SeasonKind.None)
        {
            this.Notice(connectionId, SystemNoticeKind.SeasonRunning, season, tick);
        }
        else if (known)
        {
            this.Notice(connectionId, SystemNoticeKind.SeasonEnded, told.Season, tick);
        }
    }

    private void Notice(ulong connectionId, SystemNoticeKind kind, SeasonKind season, ulong tick)
    {
        (int offset, int count) = outbound.Pending.AddRecipient(connectionId);
        outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, count, kind, s_args[(int)season], tick));
    }
}
