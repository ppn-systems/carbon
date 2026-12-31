// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Vault;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Economy.Vault;

namespace Carbon.Application.Social.Vault;

/// <summary>Lets a vault request of a guild member through, one at a time per guild (ADR-085).</summary>
internal sealed class VaultRequests(
    SocialState state,
    GuildSeats seats,
    GuildTurns turns,
    VaultOperation operation,
    VaultRecords records,
    VaultMessages messages) : IGuildVaultService
{
    public ValueTask OpenAsync(ulong connectionId) => this.HandleAsync(connectionId, new VaultOrder(GuildVaultAction.Open));

    public ValueTask DepositAsync(ulong connectionId, int bagSlot, int vaultSlot, ushort quantity, ushort expectedItemId) =>
        this.HandleAsync(connectionId, new VaultOrder(GuildVaultAction.Deposit)
        {
            BagSlot = bagSlot,
            VaultSlot = vaultSlot,
            Quantity = quantity,
            ExpectedItemId = expectedItemId,
        });

    public ValueTask WithdrawAsync(ulong connectionId, int vaultSlot, int bagSlot, ushort quantity, ushort expectedItemId) =>
        this.HandleAsync(connectionId, new VaultOrder(GuildVaultAction.Withdraw)
        {
            VaultSlot = vaultSlot,
            BagSlot = bagSlot,
            Quantity = quantity,
            ExpectedItemId = expectedItemId,
        });

    public ValueTask DonateAsync(ulong connectionId, long gold) =>
        this.HandleAsync(connectionId, new VaultOrder(GuildVaultAction.Donate) { Gold = gold });

    private async ValueTask HandleAsync(ulong connectionId, VaultOrder request)
    {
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
