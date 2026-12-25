// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Bosses;

/// <summary>
/// Keeps the latest <see cref="WorldBossStatus"/> (ADR-102 D9). Packets arrive on the network thread; the HUD and the
/// maps read a copy. The server repeats the status once a second, so a silent one goes stale and is hidden.
/// </summary>
/// <param name="nameKey">Gets the localization key of a monster archetype's name.</param>
/// <param name="clock">Client clock.</param>
internal sealed class WorldBossSession(Func<ushort, string?> nameKey, TimeProvider? clock = null) : SessionFeature, IWorldBossSession
{
    private const int StaleSeconds = 5;

    private readonly Func<ushort, string?> _nameKey = nameKey ?? throw new ArgumentNullException(nameof(nameKey));
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private WorldBossView _view;
    private DateTimeOffset _staleAt;

    /// <summary>Gets the turn on screen; default when there is none.</summary>
    public WorldBossView View
    {
        get
        {
            lock (_gate)
            {
                return _clock.GetUtcNow() < _staleAt ? _view : default;
            }
        }
    }

    /// <summary>Takes a pushed status (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(WorldBossStatus pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string key = _nameKey(pkt.Species) ?? "monster.rank.boss";
        DateTimeOffset now = _clock.GetUtcNow();
        lock (_gate)
        {
            _view = pkt.Phase == WorldBossPhase.None ? default : new WorldBossView(
                pkt.Phase,
                key,
                new Vector2(pkt.X, pkt.Y),
                now.AddMilliseconds(pkt.TimeLeftMs),
                pkt.HealthPermille,
                pkt.DamagePermille,
                pkt.Hits,
                pkt.NearSeconds,
                pkt.Qualified,
                pkt.Gold,
                pkt.Items,
                pkt.NoBuildTiles,
                pkt.Species);
            _staleAt = now.AddSeconds(StaleSeconds);
        }
    }

    /// <summary>Forgets the turn: the world session ended or the player left the Overworld.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _view = default;
            _staleAt = default;
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<WorldBossStatus>(this.OnStatus));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();

    /// <inheritdoc/>
    public override void OnZoneLeft() => this.Reset();
}
