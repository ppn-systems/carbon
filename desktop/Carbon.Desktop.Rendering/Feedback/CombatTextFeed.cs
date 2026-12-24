// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// The floating combat texts on screen: a fixed ring, so a flood of hits overwrites the oldest and allocates nothing.
/// Hits of one kind on one target that follow each other quickly add up into one number.
/// </summary>
internal sealed class CombatTextFeed
{
    /// <summary>Most texts alive at once.</summary>
    public const int Capacity = 48;

    /// <summary>Seconds a text lives.</summary>
    public const float LifeSeconds = 0.95f;

    /// <summary>A hit this soon after the last one of its kind on its target joins that number.</summary>
    public const float MergeSeconds = 0.12f;

    // World units above the event position that a text starts at: over the head, or at the chest for damage taken.
    private const float HeadHeight = 34f;
    private const float CritHeight = 38f;
    private const float ChestHeight = 20f;
    private const float ExperienceSlotSeconds = 0.3f;

    private readonly FloatingCombatText[] _ring = new FloatingCombatText[Capacity];
    private readonly StatusLevelLabels _levels = new();
    private int _next;
    private bool _left;

    public CombatTextFeed() => Array.Fill(_ring, new FloatingCombatText(default, string.Empty, default, CombatTextKind.Label, Age: LifeSeconds));

    /// <summary>Gets the slot that is <paramref name="index"/> places after the oldest; a dead one is as old as the life.</summary>
    public ref readonly FloatingCombatText FromOldest(int index) => ref _ring[(_next + index) % Capacity];

    /// <summary>Gets whether <paramref name="text"/> is still on screen.</summary>
    public static bool IsAlive(in FloatingCombatText text) => text.Age < LifeSeconds;

    /// <summary>Gets the kind of a combat event.</summary>
    public static CombatTextKind KindOf(in CombatFeedbackEvent ev) =>
        CombatFeedbackTracker.IsExperiencePopup(in ev) ? CombatTextKind.Xp
        : ev.IsHeal ? CombatTextKind.Heal
        : ev.Label is not null ? CombatTextKind.Label
        : ev.IsLocalVictim ? CombatTextKind.Taken
        : ev.IsCritical ? CombatTextKind.Crit
        : CombatTextKind.Dealt;

    /// <summary>Shows <paramref name="ev"/> in <paramref name="color"/>, adding it to a number of the same kind on the same target.</summary>
    public void Add(in CombatFeedbackEvent ev, ColorRgba color)
    {
        CombatTextKind kind = KindOf(in ev);
        if (ev.TargetNetworkId != 0UL && ev.Label is null && this.TryMerge(in ev, kind))
        {
            return;
        }

        float height = kind switch
        {
            CombatTextKind.Taken => ChestHeight,
            CombatTextKind.Crit => CritHeight,
            CombatTextKind.Dealt or CombatTextKind.Heal or CombatTextKind.Xp or CombatTextKind.Label or _ => HeadHeight,
        };
        Vector2 position = ev.WorldPosition + new Vector2(0f, -height);
        if (kind == CombatTextKind.Xp)
        {
            // Several rewards at once step aside instead of printing over each other.
            int slot = this.RecentExperienceCount() % 4;
            position += new Vector2(slot == 0 ? 0f : slot % 2 == 1 ? 14f : -12f, slot * -12f);
        }

        _left = !_left;
        _ring[_next] = new FloatingCombatText(
            position,
            CombatFeedbackTracker.ComposeText(in ev, _levels),
            color,
            kind,
            _left ? -1f : 1f,
            ev.Amount,
            ev.Label is null ? ev.TargetNetworkId : 0UL,
            ev.StatusEffectId);
        _next = (_next + 1) % Capacity;
    }

    /// <summary>Ages every text by <paramref name="dt"/> seconds.</summary>
    public void Update(float dt)
    {
        for (int i = 0; i < Capacity; i++)
        {
            ref FloatingCombatText text = ref _ring[i];
            if (IsAlive(in text))
            {
                text = text with { Age = text.Age + dt };
            }
        }
    }

    private bool TryMerge(in CombatFeedbackEvent ev, CombatTextKind kind)
    {
        for (int i = 0; i < Capacity; i++)
        {
            ref FloatingCombatText text = ref _ring[i];
            if (text.TargetNetworkId == ev.TargetNetworkId && text.Kind == kind && text.StatusEffectId == ev.StatusEffectId &&
                text.Age <= MergeSeconds)
            {
                CombatFeedbackEvent sum = ev with { Amount = text.Amount + ev.Amount };
                text = text with { Text = CombatFeedbackTracker.ComposeText(in sum, _levels), Amount = sum.Amount, Age = 0f };
                return true;
            }
        }

        return false;
    }

    private int RecentExperienceCount()
    {
        int count = 0;
        for (int i = 0; i < Capacity; i++)
        {
            if (_ring[i].Kind == CombatTextKind.Xp && _ring[i].Age < ExperienceSlotSeconds)
            {
                count++;
            }
        }

        return count;
    }
}
