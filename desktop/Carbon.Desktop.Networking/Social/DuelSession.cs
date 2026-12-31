// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.C2S;
using Carbon.Contracts.Entities.Duels.S2C;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Social;

/// <summary>
/// Consensual duels (ADR-084): sends intents and keeps the latest <see cref="DuelChangedEvent"/> for the HUD. Packets arrive on
/// the network thread; the HUD reads an immutable snapshot.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="clock">Client clock.</param>
internal sealed class DuelSession(PacketOutbox outbox, TimeProvider? clock = null) : SessionFeature, IDuelSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private DuelView? _current;
    private (DuelResult Result, ulong OpponentNetworkId, DateTimeOffset At) _lastEnd;

    /// <inheritdoc/>
    public DuelView? Current => Volatile.Read(ref _current);

    /// <inheritdoc/>
    public (DuelResult Result, ulong OpponentNetworkId, DateTimeOffset At) LastEnd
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
    public bool TryInvite(ulong targetNetworkId)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<InviteToDuel>(session, p => p.TargetNetworkId = targetNetworkId);
        return true;
    }

    /// <inheritdoc/>
    public bool TryAccept(ulong challengerNetworkId)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<AcceptDuel>(session, p => p.TargetNetworkId = challengerNetworkId);
        return true;
    }

    /// <inheritdoc/>
    public bool TryDecline(ulong challengerNetworkId)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DeclineDuel>(session, p => p.TargetNetworkId = challengerNetworkId);
        return true;
    }

    /// <inheritdoc/>
    public bool TryForfeit()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<ForfeitDuel>(session, static _ => { });
        return true;
    }

    /// <summary>Takes a pushed duel state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(DuelChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        DateTimeOffset now = _clock.GetUtcNow();
        if (pkt.Phase == DuelPhase.Ended)
        {
            lock (_gate)
            {
                _lastEnd = (pkt.Result, pkt.OpponentNetworkId, now);

                // A refusal carries no ring; only the end of an invitation or duel takes it off the screen.
                if (pkt.Radius > 0f)
                {
                    Volatile.Write(ref _current, null);
                }
            }

            return;
        }

        Volatile.Write(ref _current, new DuelView(
            pkt.Phase,
            pkt.Incoming,
            pkt.OpponentNetworkId,
            string.Empty, // the HUD names the opponent from the player it sees
            new Vector2(pkt.CenterX, pkt.CenterY),
            pkt.Radius,
            now,
            now.AddMilliseconds(pkt.TimeLeftMs),
            pkt.ReturnMs == 0U ? null : now.AddMilliseconds(pkt.ReturnMs)));
    }

    /// <summary>Forgets the duel (the world session ended).</summary>
    public void Reset()
    {
        lock (_gate)
        {
            Volatile.Write(ref _current, null);
            _lastEnd = default;
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<DuelChangedEvent>(this.OnStatus));
}
