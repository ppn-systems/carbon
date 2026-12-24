// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.PlayerTrade;

/// <summary>
/// Player-to-player trade (ADR-059): sends requests, answers, offers and button presses, and keeps the requests waiting
/// for an answer and the latest <see cref="PlayerTradeStatus"/> for the HUD. Packets arrive on the network thread; the
/// HUD reads immutable snapshots.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
/// <param name="clock">Client clock.</param>
public sealed class PlayerTradeSession(Func<TcpSession?> tcp, TimeProvider? clock = null) : IPlayerTradeSession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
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

        _ = SendAsync<PlayerTradeRequest>(session, p => p.TargetNetworkId = targetNetworkId);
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

        _ = SendAsync<PlayerTradeRespond>(session, p =>
        {
            p.RequesterNetworkId = requesterNetworkId;
            p.Accept = accept;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TrySetOffer(long gold, ReadOnlySpan<(ushort BagSlot, ushort ItemId, ushort Quantity)> lines)
    {
        if (this.Active is not { IsWindowOpen: true } trade || lines.Length > PlayerTradeOffer.MaxLines || gold < 0 ||
            this.Connected() is not TcpSession session)
        {
            return false;
        }

        ushort[] slots = new ushort[lines.Length];
        ushort[] items = new ushort[lines.Length];
        ushort[] quantities = new ushort[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            (slots[i], items[i], quantities[i]) = lines[i];
        }

        _ = SendAsync<PlayerTradeOffer>(session, p =>
        {
            p.SessionId = trade.SessionId;
            p.Gold = gold;
            p.BagSlots = slots;
            p.ItemIds = items;
            p.Quantities = quantities;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TrySend(PlayerTradeAction action)
    {
        if (this.Active is not PlayerTradeView trade || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<PlayerTradeCommand>(session, p =>
        {
            p.SessionId = trade.SessionId;
            p.Action = action;
            p.Revision = trade.Revision;
        });
        return true;
    }

    /// <summary>Takes a trade request (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnInvite(PlayerTradeInvite pkt)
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
    public void OnStatus(PlayerTradeStatus pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        DateTimeOffset now = _clock.GetUtcNow();
        if (pkt.Phase == PlayerTradePhase.Closed)
        {
            lock (_gate)
            {
                _lastEnd = (pkt.Result, now);
                if (_active is null || pkt.SessionId == 0U || _active.SessionId == pkt.SessionId)
                {
                    // A refusal (session 0) only ends a request that is still waiting for its first status.
                    if (pkt.SessionId != 0U || _active is not { Phase: PlayerTradePhase.Open or PlayerTradePhase.Locked })
                    {
                        Volatile.Write(ref _active, null);
                    }
                }
            }

            this.DropInvite(pkt.PartnerNetworkId);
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
    public static PlayerTradeView ToView(PlayerTradeStatus pkt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        int count = Math.Min(pkt.ItemIds?.Length ?? 0, Math.Min(pkt.BagSlots?.Length ?? 0, pkt.Quantities?.Length ?? 0));
        int mine = Math.Min(pkt.MyLineCount, count);
        PlayerTradeLineView[] myLines = new PlayerTradeLineView[mine];
        PlayerTradeLineView[] theirLines = new PlayerTradeLineView[count - mine];
        for (int i = 0; i < count; i++)
        {
            ItemSlot item = new(
                pkt.ItemIds![i],
                pkt.Quantities![i],
                Durability: At(pkt.Durabilities, i),
                UpgradeLevel: At(pkt.UpgradeLevels, i),
                Enchantments: new ItemEnchantments(At(pkt.EnchantLines, i), At(pkt.EnchantCounts, i)),
                Sockets: new ItemSockets(At(pkt.Sockets, i)));
            PlayerTradeLineView line = new(pkt.BagSlots![i], item);
            if (i < mine)
            {
                myLines[i] = line;
            }
            else
            {
                theirLines[i - mine] = line;
            }
        }

        byte flags = pkt.TradeFlags;
        return new PlayerTradeView(
            pkt.SessionId,
            pkt.Phase,
            pkt.PartnerNetworkId,
            pkt.PartnerName ?? string.Empty,
            pkt.Revision,
            now.AddMilliseconds(pkt.ConfirmCountdownMs),
            (flags & PlayerTradeStatus.FlagMyLocked) != 0,
            (flags & PlayerTradeStatus.FlagTheirLocked) != 0,
            (flags & PlayerTradeStatus.FlagMyConfirmed) != 0,
            (flags & PlayerTradeStatus.FlagTheirConfirmed) != 0,
            pkt.MyGold,
            pkt.TheirGold,
            myLines,
            theirLines,
            pkt.Result);
    }

    private static T At<T>(T[]? column, int i)
        where T : struct => column is not null && i < column.Length ? column[i] : default;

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

    private TcpSession? Connected() => _tcp() is { IsConnected: true } session ? session : null;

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
            // A dropped connection is handled by the session's own fault path; the trade window just stays as it was.
        }
    }
}
