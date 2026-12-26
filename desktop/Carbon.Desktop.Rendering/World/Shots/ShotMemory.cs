// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// The last places of the shots in the air, at most <see cref="Capacity"/>, the oldest leaving first. A frame looks, sees
/// each shot, and takes those it did not see again. Forgetting takes none.
/// </summary>
internal sealed class ShotMemory
{
    /// <summary>Most shots remembered.</summary>
    public const int Capacity = 64;

    private readonly Seen[] _seen = new Seen[Capacity];
    private int _count;
    private uint _look;
    private ulong _first;

    /// <summary>Starts the look of a frame.</summary>
    public void Look() => _look++;

    /// <summary>Takes one shot in the air; <paramref name="shown"/> says whether it is on the screen.</summary>
    public void See(ulong id, ushort number, Vector2 at, Vector2 velocity, bool shown)
    {
        int slot = this.SlotOf(id);
        Vector2 way = velocity.LengthSquared() > 1e-4f ? Vector2.Normalize(velocity) : slot >= 0 ? _seen[slot].Way : Vector2.UnitX;
        if (slot < 0)
        {
            slot = _count < Capacity ? _count++ : this.Oldest();
            _seen[slot].Sequence = ++_first;
        }

        _seen[slot] = _seen[slot] with { Id = id, Number = number, At = at, Way = way, Shown = shown, Look = _look };
    }

    /// <summary>
    /// Writes the shots that were on the screen and were not seen in this look into <paramref name="gone"/>, forgets every
    /// shot not seen, and gets how many were written.
    /// </summary>
    public int TakeGone(Span<DepartedShot> gone)
    {
        int written = 0;
        for (int i = _count - 1; i >= 0; i--)
        {
            ref readonly Seen shot = ref _seen[i];
            if (shot.Look == _look)
            {
                continue;
            }

            if (shot.Shown && written < gone.Length)
            {
                gone[written++] = new DepartedShot(shot.Number, shot.At, shot.Way);
            }

            _seen[i] = _seen[--_count];
        }

        return written;
    }

    /// <summary>Forgets every shot.</summary>
    public void Forget() => _count = 0;

    private int SlotOf(ulong id)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_seen[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private int Oldest()
    {
        int oldest = 0;
        for (int i = 1; i < _count; i++)
        {
            if (_seen[i].Sequence < _seen[oldest].Sequence)
            {
                oldest = i;
            }
        }

        return oldest;
    }

    private record struct Seen(ulong Id, ushort Number, Vector2 At, Vector2 Way, bool Shown, uint Look, ulong Sequence);
}
