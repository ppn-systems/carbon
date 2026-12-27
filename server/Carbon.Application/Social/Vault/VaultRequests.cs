// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.GuildVault;

namespace Carbon.Application.Social.Vault;

/// <summary>Lets a vault request of a guild member through, one at a time per guild (ADR-085).</summary>
internal sealed class VaultRequests(
    SocialState state,
    GuildSeats seats,
    GuildTurns turns,
    VaultOperation operation,
    VaultRecords records,
    VaultMessages messages)
{
    public async ValueTask HandleAsync(ulong connectionId, GuildVaultRequest request)
    {
        if (request.Action > GuildVaultAction.Donate)
        {
            messages.Refuse(connectionId, request.Action, GuildVaultResult.Invalid);
            return;
        }

        if (!seats.TryGet(connectionId, out GuildSeat member))
        {
            messages.Refuse(connectionId, request.Action, GuildVaultResult.NotInGuild);
            return;
        }

        Guid guildId = member.Guild.Id;
        SemaphoreSlim turn = await turns.TakeAsync(guildId).ConfigureAwait(false);
        try
        {
            // Read again in the guild's turn: a kick or a rank change that was running has finished.
            if (!seats.TryGet(connectionId, out GuildSeat current) || current.Guild.Id != guildId)
            {
                messages.Refuse(connectionId, request.Action, GuildVaultResult.NotInGuild);
                return;
            }

            await state.DrainSavesAsync().ConfigureAwait(false);
            await operation.RunAsync(current, request).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            records.Failed(guildId, ex);
            messages.Refuse(connectionId, request.Action, GuildVaultResult.StorageFailed);
        }
        finally
        {
            _ = turn.Release();
        }
    }
}
