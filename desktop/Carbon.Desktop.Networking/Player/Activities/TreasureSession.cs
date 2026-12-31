// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Adventures.Treasure.C2S;
using Carbon.Contracts.Adventures.Treasure.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player.Activities;

/// <summary>Follows the server's pushes about the own treasure hunt (ADR-088 D8).</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
/// <param name="answered">Shows the localization key of an answer to the player.</param>
/// <param name="began">Starts the player's own act where they stand.</param>
internal sealed class TreasureSession(Func<TcpSession?> tcp, Action<string> answered, Action<PlayerAct> began) : SessionFeature, ITreasureSession
{
    private readonly Action<string> _answered = answered ?? throw new ArgumentNullException(nameof(answered));
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Action<PlayerAct> _began = began ?? throw new ArgumentNullException(nameof(began));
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

    /// <inheritdoc/>
    public bool TryDig()
    {
        if (!this.View.CanDig)
        {
            return false;
        }

        _began(PlayerAct.Dig);
        _ = this.SendAsync<DigTreasure>(MutationReplies.DigTreasure);
        return true;
    }

    /// <inheritdoc/>
    public bool TryGiveUp()
    {
        if (!this.View.IsHunting)
        {
            return false;
        }

        _ = this.SendAsync<AbandonTreasureHunt>(MutationReplies.AbandonTreasureHunt);
        return true;
    }

    // What happens next arrives as a push; only a refusal is worth a word of its own.
    private async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(Func<MutationResult, bool> reply)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
        this.OnAnswer(await MutationRequests.SendAsync(_tcp(), lease.Value, reply).ConfigureAwait(false));
    }

    /// <summary>Takes the server's answer to a request of the tracker (network thread).</summary>
    public void OnAnswer(OpStatus status)
    {
        if (status != OpStatus.Ok)
        {
            _answered(status == OpStatus.RateLimited ? RequestRejections.TooFastKey : "refusal.forbidden");
        }
    }

    /// <summary>Applies one push (network thread).</summary>
    public void OnStatus(TreasureChangedEvent packet)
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
        if (TreasureEventText.KeyOf(happened) is string key && happened is not (TreasureEvent.Searching or TreasureEvent.Digging or TreasureEvent.Circle))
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

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<TreasureChangedEvent>(this.OnStatus));
}
