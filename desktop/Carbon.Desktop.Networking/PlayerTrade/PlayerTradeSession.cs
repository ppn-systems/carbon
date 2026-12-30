// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Exchange.C2S;
using Carbon.Contracts.Items.Exchange.S2C;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.PlayerTrade;

/// <summary>
/// Player-to-player trade (ADR-059): sends requests, answers, offers and button presses, and keeps the requests waiting
/// for an answer and the latest <see cref="PlayerTradeChangedEvent"/> for the HUD. Packets arrive on the network thread; the
/// HUD reads immutable snapshots.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="clock">Client clock.</param>
internal sealed class PlayerTradeSession(PacketOutbox outbox, TimeProvider? clock = null) : SessionFeature, IPlayerTradeSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private PlayerTradeInviteView[] _invites = [];
    private PlayerTradeView? _active;
    private (PlayerTradeResult Result, DateTimeOffset At) _lastEnd;

    /// <inheritdoc/>
    public PlayerTradeView? Active => Volatile.Read(ref _active);

    /// <inheritdoc/>
    public IReadOnlyList<PlayerTradeInviteView> Invites => Volatile.Read(ref _invites);

    /// <inheritdoc/>
    public (PlayerTradeResult Result, DateTimeOffset At) LastEnd
    {
        get
        {
            lock (_gate)
            {
                return _lastEnd;
            }
        }
    }

    /// <inheritdoc/>
    public bool TryRequest(ulong targetNetworkId)
    {
        if (targetNetworkId == 0UL || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<RequestPlayerTrade>(session, p => p.TargetNetworkId = targetNetworkId);
        return true;
    }

    /// <inheritdoc/>
    public bool TryRespond(ulong requesterNetworkId, bool accept)
    {
        this.DropInvite(requesterNetworkId);
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<AnswerPlayerTrade>(session, p =>
        {
            p.RequesterNetworkId = requesterNetworkId;
            p.Accept = accept;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TrySetOffer(PlayerTradeView shown, long gold, ReadOnlySpan<PlayerTradeLine> lines)
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (!shown.IsWindowOpen || lines.Length > SetPlayerTradeOffer.MaxItems || gold < 0 || this.Connected() is not TcpSession session)
        {
            return false;
        }

        BagItemWire[] items = new BagItemWire[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            (ushort slot, ItemSlot item) = lines[i];
            items[i] = new BagItemWire { Slot = slot, ItemId = (ushort)item.ItemId, Quantity = (ushort)Math.Clamp(item.Quantity, 0, ushort.MaxValue) };
        }

        _ = PacketOutbox.SendAsync<SetPlayerTradeOffer>(session, p =>
        {
            p.SessionId = shown.SessionId;
            p.Gold = gold;
            p.Items = items;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryLock(PlayerTradeView shown) =>
        this.Press<LockPlayerTrade>(shown, p => (p.SessionId, p.Revision) = (shown.SessionId, shown.Revision));

    public bool TryUnlock(PlayerTradeView shown) => this.Press<UnlockPlayerTrade>(shown, p => p.SessionId = shown.SessionId);

    public bool TryConfirm(PlayerTradeView shown) =>
        this.Press<ConfirmPlayerTrade>(shown, p => (p.SessionId, p.Revision) = (shown.SessionId, shown.Revision));

    public bool TryCancel(PlayerTradeView shown) => this.Press<CancelPlayerTrade>(shown, p => p.SessionId = shown.SessionId);

    private bool Press<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(PlayerTradeView shown, Action<TPacket> fill)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<TPacket>(session, fill);
        return true;
    }

    public void OnInvite(PlayerTradeInvitedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        DateTimeOffset now = _clock.GetUtcNow();
        PlayerTradeInviteView invite = new(pkt.RequesterNetworkId, pkt.RequesterName ?? string.Empty, now, now.AddSeconds(pkt.ExpiresInSeconds));
        lock (_gate)
        {
            List<PlayerTradeInviteView> next = new(_invites.Length + 1);
            foreach (PlayerTradeInviteView held in _invites)
            {
                if (held.RequesterNetworkId != invite.RequesterNetworkId && held.ExpiresAt > now)
                {
                    next.Add(held);
                }
            }

            next.Add(invite);
            Volatile.Write(ref _invites, [.. next]);
        }
    }

    /// <summary>Takes a pushed trade state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(PlayerTradeChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        DateTimeOffset now = _clock.GetUtcNow();
        if (pkt.Phase == PlayerTradePhase.Closed)
        {
            lock (_gate)
            {
                _lastEnd = (pkt.Result, now);
                if (_active is { } held && held.SessionId == pkt.SessionId)
                {
                    Volatile.Write(ref _active, null);
                }
            }

            // A refusal (session 0) is about what was just asked, never about the trade or request already held.
            if (pkt.SessionId != 0U)
            {
                this.DropInvite(pkt.PartnerNetworkId);
            }

            return;
        }

        PlayerTradeView view = ToView(pkt, now);
        Volatile.Write(ref _active, view);
        if (view.IsWindowOpen)
        {
            this.DropInvite(view.PartnerNetworkId);
        }
    }

    /// <summary>Forgets every trade and request (the world session ended).</summary>
    public void Reset()
    {
        lock (_gate)
        {
            Volatile.Write(ref _invites, []);
            Volatile.Write(ref _active, null);
            _lastEnd = default;
        }
    }

    /// <summary>Builds the view of a pushed trade state (also used by tests).</summary>
    /// <param name="pkt">The packet.</param>
    /// <param name="now">Client time it arrived.</param>
    /// <returns>The view.</returns>
    public static PlayerTradeView ToView(PlayerTradeChangedEvent pkt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        PlayerTradeLine[] myLines = ToLines(pkt.MyLines);
        PlayerTradeLine[] theirLines = ToLines(pkt.TheirLines);
        TradeConsent consent = pkt.Consent;
        return new PlayerTradeView(
            pkt.SessionId,
            pkt.Phase,
            pkt.PartnerNetworkId,
            pkt.PartnerName ?? string.Empty,
            pkt.Revision,
            now.AddMilliseconds(pkt.ConfirmCountdownMs),
            (consent & TradeConsent.MyLocked) != 0,
            (consent & TradeConsent.TheirLocked) != 0,
            (consent & TradeConsent.MyConfirmed) != 0,
            (consent & TradeConsent.TheirConfirmed) != 0,
            pkt.MyGold,
            pkt.TheirGold,
            myLines,
            theirLines,
            pkt.Result);
    }

    private static PlayerTradeLine[] ToLines(TradeLineWire[]? rows)
    {
        rows ??= [];
        PlayerTradeLine[] lines = new PlayerTradeLine[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            lines[i] = new PlayerTradeLine(rows[i].BagSlot, rows[i].Stack.ToItem());
        }

        return lines;
    }

    private void DropInvite(ulong requesterNetworkId)
    {
        lock (_gate)
        {
            if (Array.FindIndex(_invites, i => i.RequesterNetworkId == requesterNetworkId) >= 0)
            {
                Volatile.Write(ref _invites, Array.FindAll(_invites, i => i.RequesterNetworkId != requesterNetworkId));
            }
        }
    }

    private TcpSession? Connected() => _outbox.Ready is { IsConnected: true } session ? session : null;

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<PlayerTradeInvitedEvent>(this.OnInvite));
        subscriptions.Add(tcp.On<PlayerTradeChangedEvent>(this.OnStatus));
    }
}
