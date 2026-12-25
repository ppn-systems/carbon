// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Lightning;
using System;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The lightning strikes the server has warned of (ADR-091): each shows its ring until it lands and its bolt for a moment
/// after. The client decides nothing about who is hit. Allocation-free after construction.
/// </summary>
/// <param name="time">Clock of the countdown.</param>
/// <param name="clock">The server time a warning is counted from.</param>
internal sealed class LightningSession(TimeProvider time, ServerClock clock) : SessionFeature, ILightningSession
{
    /// <summary>How long a landed strike stays on screen, in seconds.</summary>
    public const float BoltSeconds = 0.35f;

    /// <summary>Most strikes tracked at once; a further warning replaces the oldest.</summary>
    public const int Capacity = 16;

    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly ServerClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly Lock _gate = new();
    private readonly Strike[] _strikes = new Strike[Capacity];
    private int _next;
    private uint _landed;
    private Vector2 _lastLanded;

    private struct Strike
    {
        public bool Active;
        public bool Landed;
        public Vector2 Position;
        public long Received;
        public float Seconds;
    }

    /// <summary>Records a warning.</summary>
    /// <param name="packet">The server's push.</param>
    /// <param name="serverSeconds">Latest server time the client knows, in seconds.</param>
    /// <param name="tickRate">Server ticks per second.</param>
    public void OnWarning(LightningWarning packet, double serverSeconds, int tickRate)
    {
        ArgumentNullException.ThrowIfNull(packet);
        double remaining = tickRate > 0 ? (packet.StrikeTick / (double)tickRate) - serverSeconds : LightningWarning.WarningSeconds;
        lock (_gate)
        {
            _strikes[_next] = new Strike
            {
                Active = true,
                Position = new Vector2(packet.X, packet.Y),
                Received = _time.GetTimestamp(),
                Seconds = (float)Math.Clamp(remaining, 0.0, LightningWarning.WarningSeconds),
            };
            _next = (_next + 1) % Capacity;
        }
    }

    /// <summary>Copies the strikes on screen into <paramref name="destination"/> and returns how many there are.</summary>
    public int Copy(Span<LightningView> destination)
    {
        int count = 0;
        lock (_gate)
        {
            for (int i = 0; i < _strikes.Length; i++)
            {
                if (this.Advance(ref _strikes[i], out float left) && count < destination.Length)
                {
                    destination[count++] = new LightningView(_strikes[i].Position, left);
                }
            }
        }

        return count;
    }

    /// <summary>Gets how many strikes have landed and where the latest did, for the sound of it.</summary>
    public (uint Count, Vector2 Position) Landed()
    {
        lock (_gate)
        {
            for (int i = 0; i < _strikes.Length; i++)
            {
                _ = this.Advance(ref _strikes[i], out _);
            }

            return (_landed, _lastLanded);
        }
    }

    /// <summary>Forgets every strike: the world they were in is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            Array.Clear(_strikes);
        }
    }

    private bool Advance(ref Strike strike, out float left)
    {
        left = 0f;
        if (!strike.Active)
        {
            return false;
        }

        left = strike.Seconds - (float)_time.GetElapsedTime(strike.Received).TotalSeconds;
        if (left <= 0f && !strike.Landed)
        {
            strike.Landed = true;
            _landed++;
            _lastLanded = strike.Position;
        }

        strike.Active = left > -BoltSeconds;
        return strike.Active;
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<LightningWarning>(packet => this.OnWarning(packet, _clock.Time, _clock.TickRate)));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();

    /// <inheritdoc/>
    public override void OnZoneLeft() => this.Reset();
}
