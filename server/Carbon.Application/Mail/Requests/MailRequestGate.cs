// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Application.Mail.Delivery;
using Carbon.Contracts.Items.Mail;
using Carbon.Economy.Config;
using Carbon.Economy.Mail;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail.Requests;

/// <summary>
/// What every request goes through: the world says who asks and whether they may, what ran out is settled, and a request
/// that fails still gets its one answer.
/// </summary>
internal sealed class MailRequestGate(
    MailStore store, IPreparedStepWorld<MailTicket> world, MailNews news, Func<MailConfig> config, ILogger logger, TimeProvider time)
{
    public async ValueTask ServeAsync(
        ulong connectionId, MailRequestKind request, bool atMailbox, Func<MailAsker, Task> serve)
    {
        try
        {
            MailTicket who = new() { ConnectionId = connectionId, Kind = MailRequestKind.Query, AtMailbox = atMailbox };
            await world.PrepareAsync(who).ConfigureAwait(false);
            if (who.Result != MailResultCode.Ok)
            {
                news.Notice(connectionId, request, who.Result);
                return;
            }

            MailConfig terms = config();
            long now = time.GetUtcNow().ToUnixTimeMilliseconds();
            await store.ExpireAsync(now, MailRules.KeepMs(terms)).ConfigureAwait(false);
            await serve(new MailAsker(who.CharacterId, who.CharacterName, terms, now)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MailLog.Failure(logger, request, ex);
            news.Notice(connectionId, request, MailResultCode.StorageFailed);
        }
    }
}
