// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Commands.Selectors;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.Commands.Resolution;

/// <summary>
/// Resolves target player accounts from exact account names, online character names, or single-target selectors (ADR-065).
/// </summary>
internal static class AccountTargetResolver
{
    public static async Task<AccountRecord?> ResolveAsync(
        CommandCaller caller,
        string query,
        IOnlinePlayerRoster roster,
        IWorldAdminService world,
        IConnectionRoleTracker roleTracker,
        IAccountStore accounts,
        string consoleUsage,
        CancellationToken ct)
    {
        if (TargetSelector.LooksLikeSelector(query))
        {
            CommandTargetResolver.Outcome res = await CommandTargetResolver.ResolvePlayersAsync(
                caller,
                roster,
                world,
                query,
                missingMeansSelf: false,
                consoleUsage,
                ct).ConfigureAwait(false);
            if (!res.Succeeded || res.Targets.Length != 1)
            {
                return null;
            }

            OnlinePlayerEntry matched = res.Targets[0];
            if (roleTracker.TryGetCaller(matched.ConnectionId, matched.Name, out CommandCaller? selCaller) &&
                selCaller is not null &&
                selCaller.AccountId != Guid.Empty)
            {
                return await accounts.FindByIdAsync(selCaller.AccountId, ct).ConfigureAwait(false);
            }

            return null;
        }

        if (roster.TryFindOnlinePlayer(query, out OnlinePlayerEntry online) &&
            roleTracker.TryGetCaller(online.ConnectionId, online.Name, out CommandCaller? onlineCaller) &&
            onlineCaller is not null &&
            onlineCaller.AccountId != Guid.Empty)
        {
            AccountRecord? byOnlineId = await accounts.FindByIdAsync(onlineCaller.AccountId, ct).ConfigureAwait(false);
            if (byOnlineId is not null)
            {
                return byOnlineId;
            }
        }

        return await accounts.FindByUsernameAsync(query.Trim().ToUpperInvariant(), ct).ConfigureAwait(false);
    }
}
