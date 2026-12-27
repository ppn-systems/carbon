// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.World;
using Carbon.Application.Persistence;
using Carbon.Contracts.Items.Mail;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail;

/// <summary>
/// A step that moves goods (ADR-110 D6): the world takes the player's side on its tick, their older saves finish, letter
/// and character are committed together, and the world finishes the step however the commit went.
/// </summary>
internal sealed class MailStep(IMailStore store, IPreparedStepWorld<MailTicket> world, ILogger logger, TimeProvider time)
{
    /// <summary>Runs the step; <paramref name="commit"/> writes it under an operation id at a time.</summary>
    public async Task<MailResultCode> RunAsync(MailTicket ticket, Func<Guid, long, Task<MailResultCode>> commit)
    {
        await world.PrepareAsync(ticket).ConfigureAwait(false);
        if (ticket.Result != MailResultCode.Ok)
        {
            return ticket.Result;
        }

        MailResultCode result = MailResultCode.StorageFailed;
        try
        {
            await ticket.Held!.PriorWrites.ConfigureAwait(false);
            Guid operationId = Guid.NewGuid();
            long now = time.GetUtcNow().ToUnixTimeMilliseconds();
            result = await LostAnswerCommit.CommitAsync(
                () => commit(operationId, now),
                () => store.IsCommittedAsync(operationId),
                static found => found ? MailResultCode.Ok : MailResultCode.StorageFailed,
                ex => MailLog.Failure(logger, ticket.Kind, ex),
                time).ConfigureAwait(false);
        }
        finally
        {
            await world.CompleteAsync(ticket, result == MailResultCode.Ok).ConfigureAwait(false);
        }

        return result;
    }
}
