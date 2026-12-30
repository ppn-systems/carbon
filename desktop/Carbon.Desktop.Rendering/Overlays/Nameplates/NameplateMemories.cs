// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.Overlays.Plates;

namespace Carbon.Desktop.Rendering.Overlays.Nameplates;

/// <summary>
/// What is kept of every plate from frame to frame: its fade (150 ms), the short memory that keeps an attacker's name from
/// blinking, the place it holds and the glide to it.
/// </summary>
internal sealed class NameplateMemories
{
    public const float FadeSeconds = 0.15f;

    /// <summary>Seconds a monster keeps its name after an attack.</summary>
    public const float NameLingerSeconds = 2f;

    private const int PruneAbove = 256;

    private readonly Dictionary<ulong, NameplateMemory> _plates = new(64);
    private uint _frame;

    /// <summary>Starts a frame and forgets actors that have not had a plate lately.</summary>
    public void BeginFrame()
    {
        _frame++;
        if (_plates.Count <= PruneAbove)
        {
            return;
        }

        // Removing while enumerating is supported by Dictionary and allocates nothing.
        foreach (KeyValuePair<ulong, NameplateMemory> pair in _plates)
        {
            if (_frame - pair.Value.Frame > 1U)
            {
                _ = _plates.Remove(pair.Key);
            }
        }
    }

    /// <summary>Gets how visible the plate of <paramref name="id"/> was last frame.</summary>
    public float AlphaOf(ulong id) =>
        _plates.TryGetValue(id, out NameplateMemory memory) && _frame - memory.Frame <= 1U ? memory.Alpha : 0f;

    /// <summary>
    /// Gets what the plate of <paramref name="id"/> says: <paramref name="now"/>, kept, while it is wanted, else what it
    /// said last, so that it fades with its words.
    /// </summary>
    public PlateContent Said(ulong id, in PlateContent now, bool wanted)
    {
        ref NameplateMemory memory = ref CollectionsMarshal.GetValueRefOrAddDefault(_plates, id, out _);
        if (wanted)
        {
            memory.Said = now;
        }

        return memory.Said;
    }

    /// <summary>Gets the place the plate of <paramref name="id"/> held last frame.</summary>
    public PlateSeat SeatOf(ulong id) =>
        _plates.TryGetValue(id, out NameplateMemory memory) && _frame - memory.Frame <= 1U && memory.Alpha > 0f
            ? memory.Seat
            : PlateSeat.None;

    /// <summary>
    /// Keeps the seat of the plate of <paramref name="id"/> and gets how far from its own place it stands this frame,
    /// gliding to <paramref name="offset"/>. A plate that had no place appears where it belongs. Call it before
    /// <see cref="Step"/>.
    /// </summary>
    public Vector2 Move(ulong id, PlateSeat seat, Vector2 offset, float dt, bool reduceMotion)
    {
        bool stood = this.SeatOf(id).Place != PlatePlace.None;
        ref NameplateMemory memory = ref CollectionsMarshal.GetValueRefOrAddDefault(_plates, id, out _);
        if (!stood)
        {
            memory.Move = PlateMove.At(offset);
        }
        else if (memory.Seat.Place != seat.Place)
        {
            memory.Move.SetOff(reduceMotion);
        }

        memory.Seat = seat;
        return memory.Move.Advance(offset, dt, reduceMotion);
    }

    /// <summary>Notes an attack or lets its memory run out; gets whether the actor counts as attacking.</summary>
    public bool Attacking(ulong id, bool attacksNow, float dt)
    {
        if (attacksNow)
        {
            ref NameplateMemory memory = ref CollectionsMarshal.GetValueRefOrAddDefault(_plates, id, out _);
            memory.AttackHold = NameLingerSeconds;
            memory.Frame = _frame - 1U;
            return true;
        }

        ref NameplateMemory held = ref CollectionsMarshal.GetValueRefOrNullRef(_plates, id);
        if (System.Runtime.CompilerServices.Unsafe.IsNullRef(ref held) || held.AttackHold <= 0f)
        {
            return false;
        }

        held.AttackHold -= dt;
        return held.AttackHold > 0f;
    }

    /// <summary>
    /// Moves the plate of <paramref name="id"/> towards shown or gone and returns its opacity. A plate that lost its place
    /// (<paramref name="hasPlace"/> false) is gone at once, so two plates never print over each other.
    /// </summary>
    public float Step(ulong id, bool wanted, bool hasPlace, float dt)
    {
        ref NameplateMemory memory = ref CollectionsMarshal.GetValueRefOrAddDefault(_plates, id, out _);
        float step = dt / FadeSeconds;
        float alpha = _frame - memory.Frame <= 1U ? memory.Alpha : 0f;
        memory.Alpha = !hasPlace ? 0f : Math.Clamp(wanted ? alpha + step : alpha - step, 0f, 1f);
        memory.Seat = hasPlace ? memory.Seat : PlateSeat.None;
        memory.Frame = _frame;
        return memory.Alpha;
    }
}
