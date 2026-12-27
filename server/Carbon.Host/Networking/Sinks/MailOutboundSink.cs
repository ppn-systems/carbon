// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Mail;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.S2C;
using Carbon.Host.Networking.Columns;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Mail (ADR-110): one pooled packet per recipient.</summary>
internal sealed class MailOutboundSink : IMailOutboundSink
{
    private readonly StreamSender _sender;

    public MailOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendListMailReply(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs)
    {
        ArgumentNullException.ThrowIfNull(inbox);
        ArgumentNullException.ThrowIfNull(terms);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchListMailReplyAsync(conn, page, inbox, terms, nowUnixMs, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendMailNoticeEvent(ulong connectionId, MailRequestKind request, MailResultCode result, long mailId, int unread)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchMailNoticeEventAsync(conn, request, result, mailId, unread, _sender);
        }
    }

    internal static void PopulateListMailReply(ListMailReply pkt, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs)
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

        ItemColumns columns = ItemColumns.Create(stacks);
        int next = 0;
        for (int i = 0; i < count; i++)
        {
            MailRecord mail = inbox.Mails[i];
            ids[i] = (ulong)mail.MailId;
            flags[i] = (byte)((mail.IsRead ? MailLimits.Read : 0) | (mail.IsReturned ? MailLimits.Returned : 0));
            senders[i] = mail.SenderName;
            texts[i] = mail.Text;
            gold[i] = mail.Gold;
            seconds[i] = ExpiryColumn.SecondsLeft(mail.ExpiresAtUnixMs, nowUnixMs);
            itemCounts[i] = (byte)mail.Items.Length;
            foreach (ItemSlot item in mail.Items)
            {
                columns.Set(next++, item);
            }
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
        (pkt.ItemIds, pkt.Quantities, pkt.Durabilities) = (columns.ItemIds, columns.Quantities, columns.Durabilities);
        (pkt.UpgradeLevels, pkt.EnchantLines, pkt.EnchantCounts) = (columns.UpgradeLevels, columns.EnchantLines, columns.EnchantCounts);
        pkt.Sockets = columns.Sockets;
    }

    private static async System.Threading.Tasks.Task DispatchListMailReplyAsync(
        IConnection connection, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs, StreamSender sender)
    {
        try
        {
            using PacketScope<ListMailReply> lease = PacketFactory<ListMailReply>.Acquire();
            PopulateListMailReply(lease.Value, page, inbox, terms, nowUnixMs);
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ListMailReply), ex);
        }
    }

    private static async System.Threading.Tasks.Task DispatchMailNoticeEventAsync(
        IConnection connection, MailRequestKind request, MailResultCode result, long mailId, int unread, StreamSender sender)
    {
        try
        {
            using PacketScope<MailNoticeEvent> lease = PacketFactory<MailNoticeEvent>.Acquire();
            MailNoticeEvent pkt = lease.Value;
            pkt.Request = request;
            pkt.Result = result;
            pkt.Id = unchecked((ulong)mailId);
            pkt.Unread = (ushort)Math.Clamp(unread, 0, ushort.MaxValue);
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MailNoticeEvent), ex);
        }
    }
}
