// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Application.Mail.Delivery;
using Carbon.Contracts.Items.Mail;
using Carbon.Economy.Config;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail.Requests;

/// <summary>What a player does with their own mailbox: looks into it, and reads, deletes or empties a letter.</summary>
internal sealed class MailboxRequests(MailRequestGate gate, MailStep step, MailStore store, MailNews news, ILogger logger)
{
    public ValueTask QueryAsync(ulong connectionId, bool open, int page) =>
        gate.ServeAsync(connectionId, MailRequestKind.Query, atMailbox: open, async asker =>
        {
            if (!open)
            {
                int unread = await store.CountUnreadAsync(asker.CharacterId, asker.NowUnixMs).ConfigureAwait(false);
                news.Notice(connectionId, MailRequestKind.Query, MailResultCode.Ok, unread);
                return;
            }

            MailConfig config = asker.Config;
            MailInbox inbox = await store.ListAsync(asker.CharacterId, page, MailLimits.PageSize, asker.NowUnixMs).ConfigureAwait(false);
            news.Page(
                connectionId,
                page,
                inbox,
                new MailPostageTerms(config.Postage, config.PostagePerItem, (byte)config.GoldPercent, config.MaxGold),
                asker.NowUnixMs);
        });

    public ValueTask ReadAsync(ulong connectionId, long mailId) =>
        gate.ServeAsync(connectionId, MailRequestKind.Read, atMailbox: true, async asker =>
        {
            MailResultCode done = await store.MarkReadAsync(asker.CharacterId, mailId).ConfigureAwait(false)
                ? MailResultCode.Ok
                : MailResultCode.MailGone;
            await news.AnswerAsync(connectionId, asker.CharacterId, MailRequestKind.Read, done).ConfigureAwait(false);
        });

    public ValueTask DeleteAsync(ulong connectionId, long mailId) =>
        gate.ServeAsync(connectionId, MailRequestKind.Delete, atMailbox: true, async asker =>
        {
            MailResultCode done = await store.DeleteAsync(asker.CharacterId, mailId).ConfigureAwait(false);
            await news.AnswerAsync(connectionId, asker.CharacterId, MailRequestKind.Delete, done).ConfigureAwait(false);
        });

    public ValueTask ClaimAsync(ulong connectionId, long mailId) =>
        gate.ServeAsync(connectionId, MailRequestKind.Claim, atMailbox: true, async asker =>
        {
            MailRecord? mail = await store.FindAsync(asker.CharacterId, mailId, asker.NowUnixMs).ConfigureAwait(false);
            if (mail is null || !mail.HasContents)
            {
                news.Notice(connectionId, MailRequestKind.Claim, MailResultCode.MailGone);
                return;
            }

            MailTicket ticket = new()
            {
                ConnectionId = connectionId,
                Kind = MailRequestKind.Claim,
                AtMailbox = true,
                Mail = mail,
                Counterparty = mail.SenderId,
            };
            MailResultCode result = await step.RunAsync(
                ticket, (operationId, now) => store.ClaimAsync(new MailClaimCommit(operationId, ticket.Held!.Record, mailId, now))).ConfigureAwait(false);
            if (result == MailResultCode.Ok)
            {
                MailLog.Claimed(logger, ticket.CharacterId, mailId, mail.Items.Length, mail.Gold);
            }

            await news.AnswerAsync(connectionId, ticket.CharacterId, MailRequestKind.Claim, result).ConfigureAwait(false);
        });
}
