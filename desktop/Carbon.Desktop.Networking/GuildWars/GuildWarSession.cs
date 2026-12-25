// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Combat.War;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.C2S;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.GuildWars;

/// <summary>
/// Scheduled guild wars (ADR-097): sends intents and keeps the latest <see cref="GuildWarStatus"/> for the HUD. Packets
/// arrive on the network thread; the HUD reads an immutable snapshot.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="clock">Client clock.</param>
internal sealed class GuildWarSession(PacketOutbox outbox, TimeProvider? clock = null) : SessionFeature, IGuildWarSession
{
    private const int StaleSeconds = 5;

    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private GuildWarView? _current;
    private (GuildWarResult Result, string OpponentName, int Renown, DateTimeOffset At) _lastNotice;

    /// <inheritdoc/>
    public GuildWarView? Current => Volatile.Read(ref _current) is { } view && _clock.GetUtcNow() < view.ExpiresAt ? view : null;

    /// <inheritdoc/>
    public (GuildWarResult Result, string OpponentName, int Renown, DateTimeOffset At) LastNotice
    {
        get
        {
            lock (_gate)
            {
                return _lastNotice;
            }
        }
    }

    /// <inheritdoc/>
    public bool TrySend(GuildWarAction action, string targetTag)
    {
        ArgumentNullException.ThrowIfNull(targetTag);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync(session, action, targetTag);
        return true;
    }

    /// <summary>Takes a pushed war state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(GuildWarStatus pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        DateTimeOffset now = _clock.GetUtcNow();
        lock (_gate)
        {
            // A refusal carries no war and leaves the one on screen alone.
            if (pkt.Phase == GuildWarPhase.None)
            {
                _lastNotice = (pkt.Result, string.Empty, 0, now);
                return;
            }

            bool ended = pkt.Phase == GuildWarPhase.Ended;
            if (ended)
            {
                _lastNotice = (pkt.Result, pkt.OpponentName, pkt.Renown, now);
            }

            Volatile.Write(ref _current, new GuildWarView(
                pkt.Phase,
                pkt.Result,
                pkt.OpponentName,
                pkt.OpponentTag,
                pkt.Incoming,
                pkt.SignedUp,
                pkt.Arena,
                pkt.OwnCount,
                pkt.EnemyCount,
                pkt.OwnScore,
                pkt.EnemyScore,
                pkt.CentreFlag,
                pkt.NorthFlag,
                pkt.SouthFlag,
                pkt.Renown,
                now.AddMilliseconds(pkt.TimeLeftMs),
                pkt.RespawnMs == 0U ? null : now.AddMilliseconds(pkt.RespawnMs),
                now.AddSeconds(ended ? GuildWarRules.ResultSeconds : StaleSeconds)));
        }
    }

    /// <summary>Forgets the war and its last notice (the world session ended).</summary>
    public void Reset()
    {
        lock (_gate)
        {
            Volatile.Write(ref _current, null);
            _lastNotice = default;
        }
    }

    private static async Task SendAsync(TcpSession session, GuildWarAction action, string targetTag)
    {
        try
        {
            using PacketScope<GuildWarCommand> lease = PacketFactory<GuildWarCommand>.Acquire();
            lease.Value.Action = action;
            lease.Value.TargetTag = targetTag;
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A dropped connection is handled by the session's own fault path.
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<GuildWarStatus>(this.OnStatus));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();
}
