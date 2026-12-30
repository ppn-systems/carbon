// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Application.Mail.Requests;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Items.Mail;
using Carbon.Economy.Config;
using Carbon.Economy.Mail;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail.Delivery;

/// <summary>Sending a letter: its form, whom it goes to, and the step that takes what it carries.</summary>
internal sealed class MailSending(
    MailRequestGate gate, MailRecipients recipients, MailStep step, MailStore store, MailNews news, ChatProfanityMask mask, ILogger logger)
{
    public async ValueTask SendAsync(
        ulong connectionId, string recipient, string text, long gold, IReadOnlyList<MailLine> lines, MailConfig config)
    {
        string message = string.Empty;
        if (!ChatTextSanitizer.TryCleanName(recipient, MailLimits.MaxNameLength, out string name) ||
            lines.Count > MailLimits.MaxItems || gold < 0L || gold > config.MaxGold ||
            (!string.IsNullOrWhiteSpace(text) && !ChatTextSanitizer.TryClean(text, MailLimits.MaxTextLength, out message)))
        {
            news.Notice(connectionId, MailRequestKind.Send, MailResultCode.Invalid);
            return;
        }

        await gate.ServeAsync(connectionId, MailRequestKind.Send, atMailbox: true, async asker =>
        {
            MailAddressee to = await recipients.FindAsync(asker, name, message.Length > 0).ConfigureAwait(false);
            if (to.Refusal != MailResultCode.Ok)
            {
                news.Notice(connectionId, MailRequestKind.Send, to.Refusal);
                return;
            }

            MailTicket ticket = new()
            {
                ConnectionId = connectionId,
                Kind = MailRequestKind.Send,
                AtMailbox = true,
                Lines = lines,
                Gold = gold,
                Postage = MailRules.Postage(asker.Config, lines.Count, gold),
                Counterparty = to.Recipient!.CharacterId,
            };
            await this.PostAsync(ticket, asker.Config, to, mask.Apply(message)).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private async Task PostAsync(MailTicket ticket, MailConfig config, MailAddressee to, string message)
    {
        MailRecipient recipient = to.Recipient!;
        long id = Random.Shared.NextInt64(1L, long.MaxValue);
        MailResultCode result = await step.RunAsync(ticket, (operationId, now) => store.SendAsync(new MailSendCommit(
            operationId,
            ticket.Held!.Record,
            new MailRecord(
                id,
                ticket.CharacterId,
                ticket.CharacterName,
                recipient.CharacterId,
                recipient.Name,
                message,
                ticket.Gold,
                ticket.Attached,
                MailRules.ExpiresAt(config, now)),
            config.SendsPerDay,
            to.InboxSize,
            now))).ConfigureAwait(false);
        if (result == MailResultCode.Ok)
        {
            MailLog.Sent(logger, ticket.CharacterId, recipient.CharacterId, id, ticket.Attached.Length, ticket.Gold, ticket.Postage);
        }

        await news.AnswerAsync(ticket.ConnectionId, ticket.CharacterId, MailRequestKind.Send, result).ConfigureAwait(false);
        if (result == MailResultCode.Ok)
        {
            await news.ArrivedAsync(recipient).ConfigureAwait(false);
        }
    }
}
