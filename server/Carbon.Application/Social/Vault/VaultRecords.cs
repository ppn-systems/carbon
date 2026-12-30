// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Vault;
using Carbon.Application.Data.Stores.Social;
using Carbon.Contracts.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social.Vault;

/// <summary>The saved side of the vault: what can be read for a member, and atomic commits.</summary>
internal sealed partial class VaultRecords(GuildVaultStore store, ILogger logger)
{
    public Task<GuildVaultRecord> LoadAsync(Guid guildId) => store.LoadAsync(guildId);

    /// <summary>Gets how many stacks the character took since <paramref name="dayStartUnixMs"/>.</summary>
    public Task<int> CountWithdrawalsAsync(Guid guildId, Guid characterId, long dayStartUnixMs) =>
        store.CountWithdrawalsAsync(guildId, characterId, dayStartUnixMs);

    /// <summary>Gets the slots, or <see langword="null"/> when they cannot be read now.</summary>
    public async Task<IReadOnlyList<GuildVaultSlotRecord>?> TryLoadSlotsAsync(Guid guildId)
    {
        try
        {
            return (await store.LoadAsync(guildId).ConfigureAwait(false)).Slots;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.Failed(guildId, ex);
            return null;
        }
    }

    /// <summary>Gets the last log lines, or <see langword="null"/> when they cannot be read now.</summary>
    public async Task<IReadOnlyList<GuildVaultLogEntry>?> TryLoadLogAsync(Guid guildId)
    {
        try
        {
            return await store.LoadLogAsync(guildId, SocialLimits.GuildVaultLogLines).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.Failed(guildId, ex);
            return null;
        }
    }

    /// <summary>Commits the vault operation atomically.</summary>
    public async Task<bool> CommitAsync(GuildVaultCommit commit)
    {
        try
        {
            await store.CommitAsync(commit).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.Failed(commit.GuildId, ex);
            return false;
        }
    }

    public void Failed(Guid guildId, Exception exception) => LogFailure(logger, guildId, exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Guild vault operation failed (guild {GuildId}).")]
    private static partial void LogFailure(ILogger logger, Guid guildId, Exception ex);
}
