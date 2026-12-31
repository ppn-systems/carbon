// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Moderation;

/// <summary>
/// Bans an account: the flag first, so that no sign-in gets back in, then the player out of the world and off the
/// server, then the remembered sign-ins. Each step runs even when another fails (ADR-137).
/// </summary>
internal sealed class AccountBan(
    AccountStore accounts,
    RememberTokenStore rememberTokens,
    IWorldAdminService world,
    IConnectionDisconnectPort? disconnectPort)
{
    /// <summary>Runs every step and returns the <see cref="CommandFeedbackTokens"/> of those that failed, in order.</summary>
    public async Task<IReadOnlyList<string>> RunAsync(Guid accountId, string reason, Action<Exception> failed, CancellationToken ct)
    {
        List<string> lost = [];

        async Task StepAsync(string step, Func<Task> run)
        {
            try
            {
                await run().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException && !(ex is OperationCanceledException && ct.IsCancellationRequested))
            {
                failed(ex);
                lost.Add(step);
            }
        }

        await StepAsync(CommandFeedbackTokens.BanFlag, () => accounts.SetBannedAsync(accountId, true, ct)).ConfigureAwait(false);
        await StepAsync(CommandFeedbackTokens.BanConnections, () =>
        {
            world.ExpelAccount(accountId);
            disconnectPort?.DisconnectAccount(accountId, 0UL, reason);
            return Task.CompletedTask;
        }).ConfigureAwait(false);
        await StepAsync(CommandFeedbackTokens.BanSignIns, () => rememberTokens.RevokeAccountAsync(accountId, ct)).ConfigureAwait(false);
        return lost;
    }
}
