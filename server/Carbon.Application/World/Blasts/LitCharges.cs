// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// The charges that burn in one world, in a fixed buffer, oldest first; one a character at a time (ADR-228 D9). Call under
/// the world lock.
/// </summary>
internal sealed class LitCharges
{
    /// <summary>How many burn at once in a world; one more is refused before it leaves the hand.</summary>
    public const int Capacity = 32;

    private readonly LitCharge[] _charges = new LitCharge[Capacity];
    private int _count;

    /// <summary>Gets whether another charge can be lit for <paramref name="thrower"/>.</summary>
    public bool CanLight(Guid thrower)
    {
        if (_count == Capacity)
        {
            return false;
        }

        for (int i = 0; i < _count; i++)
        {
            if (_charges[i].Thrower == thrower)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Takes a charge that <see cref="CanLight"/> let through.</summary>
    public void Light(in LitCharge charge) => _charges[_count++] = charge;

    /// <summary>Takes out the oldest charge whose tick has come.</summary>
    public bool TryTakeDue(ulong tick, out LitCharge charge)
    {
        for (int i = 0; i < _count; i++)
        {
            if (tick < _charges[i].BlastTick)
            {
                continue;
            }

            charge = _charges[i];
            Array.Copy(_charges, i + 1, _charges, i, _count - i - 1);
            _charges[--_count] = default;
            return true;
        }

        charge = default;
        return false;
    }
}
