// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>The fade of every plate (150 ms) and the short memory that keeps an attacker's name from blinking.</summary>
internal sealed class NameplateFades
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
        memory.Frame = _frame;
        return memory.Alpha;
    }
}
