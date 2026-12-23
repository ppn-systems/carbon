// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Mail;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Items.Containers;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// Mail (ADR-110): one pooled packet per recipient.
internal sealed partial class WorldOutboundSink : IMailOutboundSink
{
    /// <inheritdoc/>
    public void SendMailPage(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs)
    {
        ArgumentNullException.ThrowIfNull(inbox);
        ArgumentNullException.ThrowIfNull(terms);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchMailPageAsync(conn, page, inbox, terms, nowUnixMs, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendMailNotice(ulong connectionId, MailRequestKind request, MailResultCode result, long mailId, int unread)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchMailNoticeAsync(conn, request, result, mailId, unread, _logger);
        }
    }

    internal static void PopulateMailPage(MailPage pkt, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs)
    {
        int count = inbox.Mails.Count;
        ulong[] ids = new ulong[count];
        byte[] flags = new byte[count];
        string[] senders = new string[count];
        string[] texts = new string[count];
        long[] gold = new long[count];
        int[] seconds = new int[count];
        byte[] itemCounts = new byte[count];
        int stacks = 0;
        for (int i = 0; i < count; i++)
        {
            stacks += inbox.Mails[i].Items.Length;
        }

        ItemSlot[] items = new ItemSlot[stacks];
        int next = 0;
        for (int i = 0; i < count; i++)
        {
            MailRecord mail = inbox.Mails[i];
            ids[i] = (ulong)mail.MailId;
            flags[i] = (byte)((mail.IsRead ? MailLimits.Read : 0) | (mail.IsReturned ? MailLimits.Returned : 0));
            senders[i] = mail.SenderName;
            texts[i] = mail.Text;
            gold[i] = mail.Gold;
            seconds[i] = SecondsLeft(mail.ExpiresAtUnixMs, nowUnixMs);
            itemCounts[i] = (byte)mail.Items.Length;
            mail.Items.CopyTo(items, next);
            next += mail.Items.Length;
        }

        pkt.Page = (ushort)page;
        pkt.Total = (ushort)Math.Min(inbox.Total, ushort.MaxValue);
        pkt.Unread = (ushort)Math.Min(inbox.Unread, ushort.MaxValue);
        pkt.Postage = terms.Postage;
        pkt.PostagePerItem = terms.PostagePerItem;
        pkt.GoldPercent = terms.GoldPercent;
        pkt.MaxGold = terms.MaxGold;
        pkt.Ids = ids;
        pkt.LetterFlags = flags;
        pkt.SenderNames = senders;
        pkt.Texts = texts;
        pkt.Gold = gold;
        pkt.SecondsLeft = seconds;
        pkt.ItemCounts = itemCounts;
        Columns columns = Columns.Of(items);
        (pkt.ItemIds, pkt.Quantities, pkt.Durabilities) = (columns.ItemIds, columns.Quantities, columns.Durabilities);
        (pkt.UpgradeLevels, pkt.EnchantLines, pkt.EnchantCounts) = (columns.UpgradeLevels, columns.EnchantLines, columns.EnchantCounts);
        pkt.Sockets = columns.Sockets;
    }

    private static async System.Threading.Tasks.Task DispatchMailPageAsync(
        IConnection connection, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs, ILogger logger)
    {
        try
        {
            using PacketScope<MailPage> lease = PacketFactory<MailPage>.Acquire();
            PopulateMailPage(lease.Value, page, inbox, terms, nowUnixMs);
            await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(MailPage), ex);
        }
    }

    private static async System.Threading.Tasks.Task DispatchMailNoticeAsync(
        IConnection connection, MailRequestKind request, MailResultCode result, long mailId, int unread, ILogger logger)
    {
        try
        {
            using PacketScope<MailNotice> lease = PacketFactory<MailNotice>.Acquire();
            MailNotice pkt = lease.Value;
            pkt.Request = request;
            pkt.Result = result;
            pkt.Id = unchecked((ulong)mailId);
            pkt.Unread = (ushort)Math.Clamp(unread, 0, ushort.MaxValue);
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(MailNotice), ex);
        }
    }
}
