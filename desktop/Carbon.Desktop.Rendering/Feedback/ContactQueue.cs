// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// The blows that wait until the swing that dealt them reaches its contact picture (docs/art/combat-animation.md §3.4):
/// on a LAN the server's answer arrives while the hero is still winding up. A fixed ring of <see cref="Capacity"/>: a full
/// one gives way to the blow due soonest. Nothing allocates.
/// </summary>
/// <typeparam name="T">What is shown when the blow lands.</typeparam>
internal sealed class ContactQueue<T>
    where T : struct
{
    /// <summary>Most blows waiting at once.</summary>
    public const int Capacity = 8;

    private readonly Slot[] _slots = new Slot[Capacity];

    /// <summary>Gets how many blows are waiting.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Capacity; i++)
            {
                count += _slots[i].Active ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>
    /// Gets the seconds until the hero's running swing reaches its contact picture: at most
    /// <see cref="HeroAttackTiming.MaxAnticipationSeconds"/>, and 0 for a blow that is not the hero's own, for a shot, a
    /// cast or an effect, and once contact has passed.
    /// </summary>
    /// <param name="action">The hero's action.</param>
    /// <param name="ownBlow">Whether the hero dealt the blow.</param>
    public static float SecondsUntilContact(in ActionState action, bool ownBlow)
    {
        HeroAttackStyle style = HeroAttackTiming.StyleOf(action.Kind, action.ComboStep);
        HeroAttackTiming timing = HeroAttackTiming.For(style);
        if (!ownBlow || !action.IsActive || timing.Total <= 0f || style is HeroAttackStyle.BowShot or HeroAttackStyle.StaffCast)
        {
            return 0f;
        }

        float wait = (HeroAttackPose.ImpactFraction(in timing) - action.Progress) * action.DurationSeconds;
        return Math.Clamp(wait, 0f, HeroAttackTiming.MaxAnticipationSeconds);
    }

    /// <summary>Queues <paramref name="item"/> to be shown in <paramref name="seconds"/>.</summary>
    public void Add(in T item, float seconds)
    {
        int slot = 0;
        float soonest = float.MaxValue;
        for (int i = 0; i < Capacity; i++)
        {
            if (!_slots[i].Active)
            {
                slot = i;
                break;
            }

            // Full: replace the blow that is due soonest (it would be shown within a frame anyway).
            if (_slots[i].Delay < soonest)
            {
                soonest = _slots[i].Delay;
                slot = i;
            }
        }

        _slots[slot] = new Slot { Active = true, Delay = seconds, Item = item };
    }

    /// <summary>Forgets every waiting blow, as on entering another world.</summary>
    public void Clear() => Array.Clear(_slots);

    /// <summary>Lets <paramref name="seconds"/> pass for every waiting blow.</summary>
    public void Advance(float seconds)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (_slots[i].Active)
            {
                _slots[i].Delay -= seconds;
            }
        }
    }

    /// <summary>Takes one blow whose wait is over; call until it returns <see langword="false"/>.</summary>
    public bool TryTakeDue(out T item)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (_slots[i].Active && _slots[i].Delay <= 0f)
            {
                _slots[i].Active = false;
                item = _slots[i].Item;
                return true;
            }
        }

        item = default;
        return false;
    }

    /// <summary>Gets the seconds until the first waiting blow <paramref name="match"/> accepts, or 0 when none waits.</summary>
    /// <typeparam name="TState">What the test reads.</typeparam>
    public float SecondsUntil<TState>(TState state, Func<T, TState, bool> match)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (_slots[i].Active && match(_slots[i].Item, state))
            {
                return MathF.Max(0f, _slots[i].Delay);
            }
        }

        return 0f;
    }

    /// <summary>Gets the first waiting blow <paramref name="match"/> accepts.</summary>
    /// <typeparam name="TState">What the test reads.</typeparam>
    public bool TryFind<TState>(TState state, Func<T, TState, bool> match, out T item)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (_slots[i].Active && match(_slots[i].Item, state))
            {
                item = _slots[i].Item;
                return true;
            }
        }

        item = default;
        return false;
    }

    private struct Slot
    {
        public bool Active;
        public float Delay;
        public T Item;
    }
}
