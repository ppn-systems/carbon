// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership;

/// <summary>
/// Runs a change of membership or rank while no vault operation of the guild is in flight (ADR-085), and refuses one
/// that would leave a vault behind.
/// </summary>
internal sealed class MembershipTurns(SocialState state, GuildSeats seats, GuildTurns turns, Func<ulong, Guid, ValueTask<bool>> mayEmpty)
{
    public async ValueTask RunAsync(ulong connectionId, GuildAction action, Func<ValueTask> change)
    {
        if (!seats.TryGet(connectionId, out GuildSeat seat))
        {
            await change().ConfigureAwait(false);
            return;
        }

        Guid guildId = seat.Guild.Id;
        SemaphoreSlim turn = await turns.TakeAsync(guildId).ConfigureAwait(false);
        try
        {
            if (!this.WouldEmptyGuild(connectionId, action) || await mayEmpty(connectionId, guildId).ConfigureAwait(false))
            {
                await change().ConfigureAwait(false);
            }
        }
        finally
        {
            _ = turn.Release();
        }
    }

    private bool WouldEmptyGuild(ulong connectionId, GuildAction action)
    {
        lock (state.Gate)
        {
            if (!seats.TryGetLocked(connectionId, out GuildSeat seat))
            {
                return false;
            }

            return action == GuildAction.Disband
                ? GuildPermissions.CanDisband(seat.Record.Rank)
                : action == GuildAction.Leave && seat.Guild.Members.Count <= 1;
        }
    }
}
