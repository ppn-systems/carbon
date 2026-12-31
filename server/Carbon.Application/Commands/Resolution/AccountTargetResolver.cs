// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.World.Admin.Selectors;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Resolution;

/// <summary>
/// Resolves the account a command changes: a name means the account of that name first and an online hero only when no
/// account bears it (ADR-137); a selector means heroes.
/// </summary>
internal static class AccountTargetResolver
{
    /// <summary>The account, or the answer that says why there is none.</summary>
    public readonly record struct Outcome(AccountRecord? Account, CommandOutcome Refusal);

    public static async Task<Outcome> ResolveAsync(
        CommandCaller caller,
        string query,
        IOnlinePlayerRoster roster,
        IWorldAdminService world,
        IConnectionRoleTracker roleTracker,
        AccountStore accounts,
        string consoleUsage,
        CancellationToken ct)
    {
        Outcome notFound = new(null, CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, query));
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
                return notFound;
            }

            AccountRecord? selected = await FindByHeroAsync(res.Targets[0], roleTracker, accounts, ct).ConfigureAwait(false);
            return selected is null ? notFound : new Outcome(selected, default);
        }

        AccountRecord? named = await accounts.FindByUsernameAsync(query.Trim().ToUpperInvariant(), ct).ConfigureAwait(false);
        AccountRecord? hero = roster.TryFindOnlinePlayer(query, out OnlinePlayerEntry online)
            ? await FindByHeroAsync(online, roleTracker, accounts, ct).ConfigureAwait(false)
            : null;
        if (named is not null && hero is not null && hero.Id != named.Id)
        {
            return new Outcome(null, CommandOutcome.Fail(CommandFeedbackCode.AccountAmbiguous, query, hero.Username));
        }

        return (named ?? hero) is { } account ? new Outcome(account, default) : notFound;
    }

    private static async Task<AccountRecord?> FindByHeroAsync(
        OnlinePlayerEntry hero,
        IConnectionRoleTracker roleTracker,
        AccountStore accounts,
        CancellationToken ct) =>
        roleTracker.TryGetCaller(hero.ConnectionId, hero.Name, out CommandCaller? signedIn) &&
        signedIn is not null &&
        signedIn.AccountId != Guid.Empty
            ? await accounts.FindByIdAsync(signedIn.AccountId, ct).ConfigureAwait(false)
            : null;
}
