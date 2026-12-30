// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.C2S;
using Carbon.Contracts.Social.GuildWars.S2C;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.GuildWars;

/// <summary>
/// Scheduled guild wars (ADR-097): sends intents and keeps the latest <see cref="GuildWarChangedEvent"/> for the HUD. Packets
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
    public bool TryChallenge(string targetTag)
    {
        ArgumentNullException.ThrowIfNull(targetTag);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<ChallengeGuild>(session, p => p.TargetTag = targetTag);
        return true;
    }

    /// <inheritdoc/>
    public bool TryAccept()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<AcceptGuildWar>(session, static _ => { });
        return true;
    }

    /// <inheritdoc/>
    public bool TryDecline()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DeclineGuildWar>(session, static _ => { });
        return true;
    }

    /// <inheritdoc/>
    public bool TrySignUp()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<SignUpForGuildWar>(session, static _ => { });
        return true;
    }

    /// <inheritdoc/>
    public bool TryLeave()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<LeaveGuildWar>(session, static _ => { });
        return true;
    }

    /// <summary>Takes a pushed war state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(GuildWarChangedEvent pkt)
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

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<GuildWarChangedEvent>(this.OnStatus));
}
