// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Core;
using Carbon.Contracts.Entities.Attacks.S2C;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.App.Networking.Player.Activities;

/// <summary>
/// The charges the server has told of (ADR-228 D10), each kept for its fuse and a while after its blast. Allocation-free
/// after construction.
/// </summary>
/// <param name="time">Clock of the fuses.</param>
/// <param name="clock">The server time a fuse is counted from.</param>
internal sealed class ChargeSession(TimeProvider time, ServerClock clock) : SessionFeature, IChargeSession
{
    /// <summary>Most charges tracked at once: as many as burn in a world, and those that just went off.</summary>
    public const int Capacity = 48;

    /// <summary>How long after its blast a charge is kept, for the smoke and the scorched ground.</summary>
    public const float AfterSeconds = 4f;

    // The server's word of the own charge comes within this of the press; a refused press is answered by nothing.
    private const double OwnWithinSeconds = 2.0;

    // Presses that can wait for their word at once: one the server refuses does not unmake the one before it.
    private const int Awaited = 4;

    // No fuse of the shipped charges comes near it; a clock that is far off must not leave one lying for ever.
    private const double LongestFuse = 10.0;

    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly ServerClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly Lock _gate = new();
    private readonly Lit[] _charges = new Lit[Capacity];
    private int _next;
    private uint _count;
    private readonly (Vector2 At, long Time, bool Waits)[] _asked = new (Vector2, long, bool)[Awaited];
    private int _nextAsked;
    private long _ownLitAt;
    private float _ownFuseSeconds;

    /// <inheritdoc/>
    public bool IsOwnBurning
    {
        get
        {
            lock (_gate)
            {
                return _ownFuseSeconds > 0f && _time.GetElapsedTime(_ownLitAt).TotalSeconds < _ownFuseSeconds;
            }
        }
    }

    /// <inheritdoc/>
    public void Asked(Vector2 at)
    {
        lock (_gate)
        {
            _asked[_nextAsked] = (at, _time.GetTimestamp(), true);
            _nextAsked = (_nextAsked + 1) % Awaited;
        }
    }

    private struct Lit
    {
        public uint Number;
        public Vector2 At;
        public float ReachTiles;
        public float FuseSeconds;
        public long Received;
    }

    // Two charges are never set down by one hero, and the tile says which of all the charges told of is the own.
    private bool IsAwaitedLocked(Vector2 at)
    {
        for (int i = 0; i < _asked.Length; i++)
        {
            if (_asked[i].Waits && _asked[i].At == at && _time.GetElapsedTime(_asked[i].Time).TotalSeconds < OwnWithinSeconds)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Records a lit charge.</summary>
    /// <param name="packet">The server's push.</param>
    /// <param name="serverSeconds">Latest server time the client knows, in seconds.</param>
    /// <param name="tickRate">Server ticks per second.</param>
    public void OnLit(ChargeLitEvent packet, double serverSeconds, int tickRate)
    {
        ArgumentNullException.ThrowIfNull(packet);
        double fuse = tickRate > 0 ? (packet.BlastTick / (double)tickRate) - serverSeconds : 0.0;
        lock (_gate)
        {
            _charges[_next] = new Lit
            {
                Number = ++_count,
                At = new Vector2(packet.X, packet.Y),
                ReachTiles = packet.ReachTiles,
                FuseSeconds = (float)Math.Clamp(fuse, 0.0, LongestFuse),
                Received = _time.GetTimestamp(),
            };
            ref readonly Lit lit = ref _charges[_next];
            if (this.IsAwaitedLocked(lit.At))
            {
                (_ownLitAt, _ownFuseSeconds) = (lit.Received, lit.FuseSeconds);
                Array.Clear(_asked);
            }

            _next = (_next + 1) % Capacity;
        }
    }

    /// <summary>Copies the charges that burn or have just gone off, and returns how many there are.</summary>
    public int Copy(Span<ChargeView> destination)
    {
        int count = 0;
        lock (_gate)
        {
            for (int i = 0; i < _charges.Length && count < destination.Length; i++)
            {
                ref Lit lit = ref _charges[i];
                if (lit.Number == 0U)
                {
                    continue;
                }

                float age = (float)_time.GetElapsedTime(lit.Received).TotalSeconds;
                if (age >= lit.FuseSeconds + AfterSeconds)
                {
                    lit.Number = 0U;
                    continue;
                }

                destination[count++] = new ChargeView(lit.Number, lit.At, lit.ReachTiles, age, lit.FuseSeconds);
            }
        }

        return count;
    }

    /// <summary>Forgets every charge: the world they were in is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            Array.Clear(_charges);
            Array.Clear(_asked);
            _ownFuseSeconds = 0f;
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<ChargeLitEvent>(packet => this.OnLit(packet, _clock.Now, _clock.TickRate)));
}
