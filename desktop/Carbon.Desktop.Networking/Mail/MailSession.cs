// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Mail;

/// <summary>
/// Mail (ADR-110): sends the three mail requests, keeps the unread count and, while the player wants the window, the
/// latest <see cref="MailPage"/> (network thread).
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
public sealed class MailSession(Func<TcpSession?> tcp) : IMailSession
{
    // The poll asks the same every minute, so what writes it is built once and a frame pays nothing for the clock.
    private static readonly Action<MailQuery> s_poll = static p =>
    {
        p.Open = false;
        p.Page = 0;
    };

    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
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
        if (this.Active is null || _tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync<MailSend>(session, p =>
        {
            p.Recipient = draft.Recipient;
            p.Text = draft.Text;
            p.Gold = draft.Gold;
            p.BagSlots = [.. draft.BagSlots];
            p.ItemIds = [.. draft.ItemIds];
            p.Quantities = [.. draft.Quantities];
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryClaim(ulong mailId) => this.SendCommand(MailRequestKind.Claim, mailId);

    /// <inheritdoc/>
    public bool TryDelete(ulong mailId) => this.SendCommand(MailRequestKind.Delete, mailId);

    /// <inheritdoc/>
    public bool TryRead(ulong mailId) => this.SendCommand(MailRequestKind.Read, mailId);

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
    public void OnPage(MailPage pkt)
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
    public void OnNotice(MailNotice pkt)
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

    private static MailEntry[] Letters(MailPage pkt)
    {
        ulong[] ids = pkt.Ids ?? [];
        byte[] flags = pkt.LetterFlags ?? [];
        string[] senders = pkt.SenderNames ?? [];
        string[] texts = pkt.Texts ?? [];
        long[] gold = pkt.Gold ?? [];
        int[] seconds = pkt.SecondsLeft ?? [];
        byte[] counts = pkt.ItemCounts ?? [];
        int count = Math.Min(
            ids.Length,
            Math.Min(flags.Length, Math.Min(senders.Length, Math.Min(texts.Length, Math.Min(gold.Length, Math.Min(seconds.Length, counts.Length))))));
        int stacks = Math.Min(pkt.ItemIds?.Length ?? 0, pkt.Quantities?.Length ?? 0);
        MailEntry[] letters = new MailEntry[count];
        int next = 0;
        for (int i = 0; i < count; i++)
        {
            ItemSlot[] items = new ItemSlot[Math.Max(0, Math.Min(counts[i], stacks - next))];
            for (int k = 0; k < items.Length; k++, next++)
            {
                items[k] = Item(pkt, next);
            }

            letters[i] = new MailEntry(
                ids[i],
                (flags[i] & MailLimits.Read) != 0,
                (flags[i] & MailLimits.Returned) != 0,
                senders[i] ?? string.Empty,
                texts[i] ?? string.Empty,
                gold[i],
                seconds[i],
                items);
        }

        return letters;
    }

    private static ItemSlot Item(MailPage pkt, int i) => new(
        pkt.ItemIds[i],
        pkt.Quantities[i],
        InstanceId: 0UL,
        Durability: i < pkt.Durabilities?.Length ? pkt.Durabilities[i] : 0f,
        UpgradeLevel: i < pkt.UpgradeLevels?.Length ? pkt.UpgradeLevels[i] : (byte)0,
        FreshnessSeconds: 0f,
        Enchantments: new ItemEnchantments(i < pkt.EnchantLines?.Length ? pkt.EnchantLines[i] : 0UL, i < pkt.EnchantCounts?.Length ? pkt.EnchantCounts[i] : (byte)0),
        Sockets: new ItemSockets(i < pkt.Sockets?.Length ? pkt.Sockets[i] : (ushort)0));

    private static async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TcpSession session, Action<TPacket> populate)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        try
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            populate(lease.Value);
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    private bool SendPageQuery(int page) => this.SendQuery(p =>
    {
        p.Open = true;
        p.Page = (ushort)page;
    });

    private bool SendQuery(Action<MailQuery> populate)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync<MailQuery>(session, populate);
        return true;
    }

    private bool SendCommand(MailRequestKind action, ulong id)
    {
        if (this.Active is null || _tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync<MailCommand>(session, p =>
        {
            p.Action = action;
            p.Id = id;
        });
        return true;
    }
}
