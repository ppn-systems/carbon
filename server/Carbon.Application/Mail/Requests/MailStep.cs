// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Contracts.Items.Mail;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail.Requests;

/// <summary>
/// A step that moves goods (ADR-110 D6): the world takes the player's side on its tick, their older saves finish, letter
/// and character are committed together, and the world finishes the step however the commit went.
/// </summary>
internal sealed class MailStep(IPreparedStepWorld<MailTicket> world, ILogger logger, TimeProvider time)
{
    /// <summary>Runs the step; <paramref name="commit"/> writes it atomically.</summary>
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
            long now = time.GetUtcNow().ToUnixTimeMilliseconds();
            result = await commit(Guid.NewGuid(), now).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MailLog.Failure(logger, ticket.Kind, ex);
        }
        finally
        {
            await world.CompleteAsync(ticket, result == MailResultCode.Ok).ConfigureAwait(false);
        }

        return result;
    }
}
