// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Desktop.Abstractions.World.Activities;

namespace Carbon.Desktop.Networking.Activities;

/// <summary>The fireworks still on screen. A fixed ring: a new one replaces the oldest, and nothing allocates.</summary>
internal sealed class FireworkShow
{
    private const int Capacity = 24;
    private const float LifeSeconds = 2.4f;

    private readonly Lock _gate = new();
    private readonly (Vector2 Position, byte Kind, long LitAt, uint Number)[] _shots = new (Vector2, byte, long, uint)[Capacity];
    private uint _lit;
    private readonly TimeProvider _time;
    private int _next;

    public FireworkShow(TimeProvider time) => _time = time;

    public void Add(Vector2 position, byte kind)
    {
        lock (_gate)
        {
            _shots[_next] = (position, kind, _time.GetTimestamp(), ++_lit);
            _next = (_next + 1) % Capacity;
        }
    }

    public int Copy(Span<FireworkView> destination)
    {
        int count = 0;
        lock (_gate)
        {
            foreach ((Vector2 position, byte kind, long litAt, uint number) in _shots)
            {
                if (kind == 0 || count >= destination.Length)
                {
                    continue;
                }

                float age = (float)_time.GetElapsedTime(litAt).TotalSeconds;
                if (age < LifeSeconds)
                {
                    destination[count++] = new FireworkView(position, kind, age, number);
                }
            }
        }

        return count;
    }

    public void Clear()
    {
        lock (_gate)
        {
            Array.Clear(_shots);
        }
    }
}
