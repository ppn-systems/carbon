// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Follows the server's pushes about the own treasure hunt (ADR-088 D8).</summary>
/// <param name="answered">Shows the localization key of an answer to the player.</param>
internal sealed class TreasureSession(Action<string> answered) : SessionFeature
{
    private readonly Action<string> _answered = answered ?? throw new ArgumentNullException(nameof(answered));
    private readonly Lock _gate = new();
    private TreasureView _view;

    /// <summary>Gets the running hunt; default when there is none.</summary>
    public TreasureView View
    {
        get
        {
            lock (_gate)
            {
                return _view;
            }
        }
    }

    /// <summary>Applies one push (network thread).</summary>
    public void OnStatus(TreasureStatus packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        TreasureEvent happened = packet.Event;
        lock (_gate)
        {
            if (happened is TreasureEvent.Found or TreasureEvent.Abandoned or TreasureEvent.NoSite)
            {
                _view = default;
            }
            else
            {
                _view = packet.RadiusTiles > 0
                    ? new TreasureView(happened, packet.Tier, packet.CentreX, packet.CentreY, packet.RadiusTiles)
                    : _view with { Event = happened };
            }
        }

        // Searching, digging and the circle show on the tracker itself; the rest is worth a notice.
        if (KeyOf(happened) is string key && happened is not (TreasureEvent.Searching or TreasureEvent.Digging or TreasureEvent.Circle))
        {
            _answered(key);
        }
    }

    /// <summary>Forgets the hunt: the world it belongs to is gone, and entering one with a hunt says so again.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _view = default;
        }
    }

    /// <summary>Gets the localization key that says <paramref name="happened"/>, or <see langword="null"/>.</summary>
    public static string? KeyOf(TreasureEvent happened) => happened switch
    {
        TreasureEvent.Searching => "treasure.searching",
        TreasureEvent.Circle => "treasure.circle",
        TreasureEvent.Digging => "treasure.digging",
        TreasureEvent.DigCancelled => "treasure.cancelled",
        TreasureEvent.Far => "treasure.far",
        TreasureEvent.Near => "treasure.near",
        TreasureEvent.VeryNear => "treasure.very_near",
        TreasureEvent.Guarded => "treasure.guarded",
        TreasureEvent.GuardsGone => "treasure.guards_gone",
        TreasureEvent.Found => "treasure.found",
        TreasureEvent.Abandoned => "treasure.abandoned",
        TreasureEvent.NoSite => "treasure.no_site",
        TreasureEvent.None or _ => null,
    };

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<TreasureStatus>(this.OnStatus));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();

    /// <inheritdoc/>
    public override void OnZoneLeft() => this.Reset();
}
