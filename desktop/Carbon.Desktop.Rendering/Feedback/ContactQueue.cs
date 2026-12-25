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
    /// Gets the seconds until the hero's running swing reaches its contact picture, and 0 for a blow that is not the
    /// hero's own, for a shot, a cast or an effect, and once contact has passed.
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

        return MathF.Max(0f, (HeroAttackPose.ImpactFraction(in timing) - action.Progress) * action.DurationSeconds);
    }

    /// <summary>Queues <paramref name="item"/> to be shown when the swing of <paramref name="action"/> makes contact.</summary>
    /// <param name="item">What is shown.</param>
    /// <param name="action">The hero's action as it is drawn this frame.</param>
    /// <param name="ownBlow">Whether the hero dealt the blow; another's is due at once.</param>
    public void Add(in T item, in ActionState action, bool ownBlow)
    {
        float seconds = SecondsUntilContact(in action, ownBlow);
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

        _slots[slot] = new Slot
        {
            Active = true,
            Delay = seconds,
            Kind = action.Kind,
            Combo = action.ComboStep,
            Remaining = action.RemainingSeconds,
            Item = item,
        };
    }

    /// <summary>Forgets every waiting blow, as on entering another world.</summary>
    public void Clear() => Array.Clear(_slots);

    /// <summary>
    /// Reads how far the swing is now. The wait is the swing's own, not a timer's, so nothing is shown before the blade is
    /// drawn there however long the frames are; a swing that has ended or given way to another releases its blows.
    /// </summary>
    /// <param name="action">The hero's action as it is drawn this frame.</param>
    public void Follow(in ActionState action)
    {
        for (int i = 0; i < Capacity; i++)
        {
            ref Slot slot = ref _slots[i];
            if (!slot.Active || slot.Delay <= 0f)
            {
                continue;
            }

            bool sameSwing = action.IsActive && action.Kind == slot.Kind && action.ComboStep == slot.Combo &&
                action.RemainingSeconds <= slot.Remaining + 1e-4f;
            slot.Delay = sameSwing ? SecondsUntilContact(in action, ownBlow: true) : 0f;
            slot.Remaining = action.RemainingSeconds;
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

    /// <summary>Gets whether a waiting blow <paramref name="match"/> accepts.</summary>
    /// <typeparam name="TState">What the test reads.</typeparam>
    public bool Waits<TState>(TState state, Func<T, TState, bool> match) => this.TryFind(state, match, out _);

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
        public ActionAnimationKind Kind;
        public byte Combo;
        public float Remaining;
        public T Item;
    }
}
