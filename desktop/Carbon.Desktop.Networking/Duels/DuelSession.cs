// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.World.Duels;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Duels;

/// <summary>
/// Consensual duels (ADR-084): sends intents and keeps the latest <see cref="DuelStatus"/> for the HUD. Packets arrive on
/// the network thread; the HUD reads an immutable snapshot.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
/// <param name="clock">Client clock.</param>
public sealed class DuelSession(Func<TcpSession?> tcp, TimeProvider? clock = null) : IDuelSession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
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
    public bool TrySend(DuelAction action, ulong targetNetworkId)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync(session, action, targetNetworkId);
        return true;
    }

    /// <summary>Takes a pushed duel state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(DuelStatus pkt)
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

    private static async Task SendAsync(TcpSession session, DuelAction action, ulong targetNetworkId)
    {
        try
        {
            using PacketScope<DuelCommand> lease = PacketFactory<DuelCommand>.Acquire();
            lease.Value.Action = action;
            lease.Value.TargetNetworkId = targetNetworkId;
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A dropped connection is handled by the session's own fault path.
        }
    }
}
