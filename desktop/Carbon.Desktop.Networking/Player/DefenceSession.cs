// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Defence;
using System;
using System.Threading;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The client side of base defence (ADR-096): the view follows the server's pushes, and a refusal or a result is also
/// reported as a notice. The client decides nothing about the battle.
/// </summary>
/// <param name="notify">Shows the notice for a status that is not a running battle.</param>
/// <param name="clock">Milliseconds clock; the process tick count when omitted.</param>
internal sealed class DefenceSession(Action<DefencePhase, int> notify, Func<long>? clock = null) : SessionFeature, IDefenceSession
{
    /// <summary>A running battle pushes every second; a view this old means the player is no longer part of it.</summary>
    internal const long ActiveStaleMilliseconds = 5_000;

    /// <summary>How long the result of a battle stays on screen.</summary>
    internal const long ResultMilliseconds = 10_000;

    private readonly Action<DefencePhase, int> _notify = notify ?? throw new ArgumentNullException(nameof(notify));
    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private readonly Lock _gate = new();
    private DefenceView _view;
    private long _expiresAt;

    /// <summary>Gets the running battle or its fresh result; none otherwise.</summary>
    public DefenceView View
    {
        get
        {
            lock (_gate)
            {
                return _view.IsVisible && _clock() < _expiresAt ? _view : default;
            }
        }
    }

    /// <summary>Follows the server's push.</summary>
    public void OnStatus(DefenceStatus packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        bool isShown = packet.Phase is DefencePhase.Active or DefencePhase.Won or DefencePhase.PostFallen
            or DefencePhase.Abandoned or DefencePhase.Cancelled;
        if (isShown)
        {
            DefenceView next = new(
                packet.Phase,
                packet.Wave,
                packet.WaveCount,
                packet.MonstersLeft,
                (byte)MathF.Ceiling(Math.Clamp(packet.PostDurability, 0f, 1f) * 100f),
                packet.Seconds);
            lock (_gate)
            {
                _view = next;
                _expiresAt = _clock() + (next.IsActive ? ActiveStaleMilliseconds : ResultMilliseconds);
            }
        }

        if (packet.Phase is not (DefencePhase.Active or DefencePhase.None))
        {
            _notify(packet.Phase, packet.Seconds);
        }
    }

    /// <summary>Forgets the battle: the world it ran in is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _view = default;
        }
    }

    /// <summary>The notice that says a battle's phase.</summary>
    public static HudNotice NoticeFor(DefencePhase phase, int seconds)
    {
        string text = phase == DefencePhase.Cooldown
            ? GameText.Format("defence.notice.cooldown", new TextArg("minutes", (seconds + 59) / 60))
            : GameText.Get(DefenceText.NoticeKey(phase));
        return phase == DefencePhase.Won ? HudNotice.Info(text) : HudNotice.Warning(text);
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<DefenceStatus>(this.OnStatus));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();

    /// <inheritdoc/>
    public override void OnZoneLeft() => this.Reset();
}
