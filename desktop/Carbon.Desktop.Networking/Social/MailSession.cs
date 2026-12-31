// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.C2S;
using Carbon.Contracts.Items.Mail.S2C;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Social;

/// <summary>
/// Mail (ADR-110): sends the three mail requests, keeps the unread count and, while the player wants the window, the
/// latest <see cref="ListMailReply"/> (network thread).
/// </summary>
/// <param name="outbox">Where it sends from.</param>
internal sealed class MailSession(PacketOutbox outbox) : SessionFeature, IMailSession
{
    // The poll asks the same every minute, so what writes it is built once and a frame pays nothing for the clock.
    private static readonly Action<ListMail> s_poll = static p =>
    {
        p.Open = false;
        p.Page = 0;
    };

    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly Lock _gate = new();
    private MailContents? _active;
    private ReplySlot<MailReply> _reply;
    private int _unread;
    private int _page;
    private bool _wanted;

    /// <inheritdoc/>
    public MailContents? Active => Volatile.Read(ref _active);

    /// <inheritdoc/>
    public int Unread => Volatile.Read(ref _unread);

    /// <inheritdoc/>
    public bool TryPoll() => this.SendQuery(s_poll);

    /// <inheritdoc/>
    public bool TryOpen()
    {
        lock (_gate)
        {
            _wanted = true;
            _reply.Clear();
            _page = 0;
        }

        return this.SendPageQuery(0);
    }

    /// <summary>Forgets the inbox and the unread count (the world session ended).</summary>
    public void Reset()
    {
        this.Close();
        Volatile.Write(ref _unread, 0);
    }

    /// <inheritdoc/>
    public void Close()
    {
        lock (_gate)
        {
            _wanted = false;
            _reply.Clear();
            Volatile.Write(ref _active, null);
        }
    }

    /// <inheritdoc/>
    public bool TryPage(int page) => this.Active is not null && page >= 0 && this.SendPageQuery(page);

    /// <inheritdoc/>
    public bool TrySend(MailDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (this.Active is null || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        BagItemWire[] items = new BagItemWire[draft.BagSlots.Count];
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = new BagItemWire { Slot = draft.BagSlots[i], ItemId = draft.ItemIds[i], Quantity = (ushort)Math.Min(ushort.MaxValue, draft.Quantities[i]) };
        }

        _ = PacketOutbox.SendAsync<SendMail>(session, p =>
        {
            p.Recipient = draft.Recipient;
            p.Text = draft.Text;
            p.Gold = draft.Gold;
            p.Items = items;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryClaim(ulong mailId) => this.SendRequest<ClaimMail>(p => p.MailId = mailId);

    /// <inheritdoc/>
    public bool TryDelete(ulong mailId) => this.SendRequest<DeleteMail>(p => p.MailId = mailId);

    /// <inheritdoc/>
    public bool TryRead(ulong mailId) => this.SendRequest<MarkMailRead>(p => p.MailId = mailId);

    /// <inheritdoc/>
    public bool TryTakeReply(out MailReply reply)
    {
        lock (_gate)
        {
            return _reply.TryTake(out reply);
        }
    }

    /// <summary>Takes a page of the inbox (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnPage(ListMailReply pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            Volatile.Write(ref _unread, pkt.Unread);
            if (!_wanted)
            {
                return;
            }

            _page = pkt.Page;
            Volatile.Write(
                ref _active,
                new MailContents(pkt.Page, pkt.Total, Letters(pkt), pkt.Postage, pkt.PostagePerItem, pkt.GoldPercent, pkt.MaxGold));
        }
    }

    /// <summary>Takes an answer or an arrival (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnNotice(MailNoticeEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        bool again;
        int page;
        lock (_gate)
        {
            bool ok = pkt.Result == MailResultCode.Ok;
            if (ok)
            {
                Volatile.Write(ref _unread, pkt.Unread);
            }

            if (pkt.Request == MailRequestKind.Query)
            {
                if (ok || !_wanted || _active is not null)
                {
                    return;
                }

                // The window never opened.
                _wanted = false;
                _reply.Put(new MailReply(pkt.Request, pkt.Result));
                return;
            }

            _reply.Put(new MailReply(pkt.Request, pkt.Result));
            if (pkt.Result == MailResultCode.OutOfReach)
            {
                _wanted = false;
                Volatile.Write(ref _active, null);
            }

            // The page on screen is stale once a letter arrived or changed, or the server said it had.
            again = _wanted && (ok || pkt.Result == MailResultCode.MailGone);
            page = _page;
        }

        if (again)
        {
            _ = this.SendPageQuery(page);
        }
    }

    private static MailEntry[] Letters(ListMailReply pkt)
    {
        MailLetterWire[] rows = pkt.Letters ?? [];
        MailEntry[] letters = new MailEntry[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            MailLetterWire row = rows[i];
            ItemStackWire[] stacks = row.Items ?? [];
            ItemSlot[] items = new ItemSlot[stacks.Length];
            for (int k = 0; k < items.Length; k++)
            {
                items[k] = stacks[k].ToItem();
            }

            letters[i] = new MailEntry(
                row.MailId,
                row.IsRead,
                row.IsReturned,
                row.SenderName ?? string.Empty,
                row.Text ?? string.Empty,
                row.Gold,
                row.SecondsLeft,
                items);
        }

        return letters;
    }

    private bool SendPageQuery(int page) => this.SendQuery(p =>
    {
        p.Open = true;
        p.Page = (ushort)page;
    });

    private bool SendQuery(Action<ListMail> populate)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<ListMail>(session, populate);
        return true;
    }

    private bool SendRequest<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(Action<TPacket> fill)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (this.Active is null || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<TPacket>(session, fill);
        return true;
    }

    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<ListMailReply>(this.OnPage));
        subscriptions.Add(tcp.On<MailNoticeEvent>(this.OnNotice));
    }
}
