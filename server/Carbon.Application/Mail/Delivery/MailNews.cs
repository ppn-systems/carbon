// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Contracts.Items.Mail;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail.Delivery;

/// <summary>What players are told: the outcome of a request, how many letters are unopened, and that one arrived.</summary>
internal sealed class MailNews(MailStore store, MailPost post, ILogger logger, TimeProvider time)
{
    public void Notice(ulong connectionId, MailRequestKind request, MailResultCode result, int unread = 0) =>
        post.Sink.SendMailNoticeEvent(connectionId, request, result, unread);

    public void Page(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs) =>
        post.Sink.SendListMailReply(connectionId, page, inbox, terms, nowUnixMs);

    // The change is saved: a failed count must not turn the answer into "nothing moved".
    public async Task AnswerAsync(ulong connectionId, Guid characterId, MailRequestKind request, MailResultCode result)
    {
        int unread = 0;
        try
        {
            unread = await this.UnreadAsync(characterId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MailLog.Failure(logger, request, ex);
        }

        this.Notice(connectionId, request, result, unread);
    }

    public async Task ArrivedAsync(MailRecipient to)
    {
        ulong connectionId = post.FindOnline(to.Name);
        if (connectionId == 0UL)
        {
            return;
        }

        try
        {
            int unread = await this.UnreadAsync(to.CharacterId).ConfigureAwait(false);
            this.Notice(connectionId, MailRequestKind.Arrived, MailResultCode.Ok, unread);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MailLog.Failure(logger, MailRequestKind.Arrived, ex);
        }
    }

    private Task<int> UnreadAsync(Guid characterId) => store.CountUnreadAsync(characterId, time.GetUtcNow().ToUnixTimeMilliseconds());
}
