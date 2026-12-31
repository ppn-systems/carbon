// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Days.C2S;
using Carbon.Contracts.Maps.Days.S2C;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>The client side of sleeping until dawn (ADR-200): asks, and follows what the server says.</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
internal sealed class NightSleepSession(Func<TcpSession?> tcp) : SessionFeature, IHeroSleep
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Lock _gate = new();
    private NightSleepView _night;

    /// <inheritdoc/>
    public NightSleepView Night
    {
        get
        {
            lock (_gate)
            {
                return _night;
            }
        }
    }

    /// <inheritdoc/>
    public bool TrySleep()
    {
        if (this.Night.State != NightSleepState.Offered || _tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<SleepUntilDawn>(session, static _ => { });
        return true;
    }

    public void OnNightSleepChangedEvent(NightSleepChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            _night = new NightSleepView(_night.Serial + 1U, packet.State);
        }
    }

    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        ArgumentNullException.ThrowIfNull(tcp);
        ArgumentNullException.ThrowIfNull(subscriptions);
        subscriptions.Add(tcp.On<NightSleepChangedEvent>(this.OnNightSleepChangedEvent));
    }

    /// <summary>Forgets what was said: the connection, the character or the world is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _night = new NightSleepView(_night.Serial + 1U, NightSleepState.None);
        }
    }
}
