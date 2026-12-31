// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.Data.Stores.Social;
using Carbon.Application.Persistence;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Social.Vault;

/// <summary>Refuses a change that would end a guild while its vault holds anything (ADR-085).</summary>
internal sealed class VaultLeftBehind(SocialState state, GuildVaultStore store)
{
    public async ValueTask<bool> AllowsEmptyingAsync(ulong connectionId, Guid guildId)
    {
        bool hasItems;
        try
        {
            hasItems = await store.HasItemsAsync(guildId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            state.Logger.StoreFailed(ex, "Guild vault", guildId);
            state.Notices.Notify(connectionId, SystemNoticeKind.GuildStoreFailed);
            return false;
        }

        if (hasItems)
        {
            state.Notices.Notify(connectionId, SystemNoticeKind.GuildVaultNotEmpty);
            return false;
        }

        return true;
    }
}
