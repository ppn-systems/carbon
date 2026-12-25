// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Ui.Skin;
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
    private const float StarHeight = 38f;
    private const float ChestHeight = 20f;
    // Numbers of one target that start within this share the space beside it.
    private const float SlotSeconds = 0.25f;
    private const int Slots = 4;
    private const float SlotAside = 16f;
    private const float SlotRise = 14f;

    // World units within which two numbers without a known target are over the same one.
    private const float SameTargetReach = 24f;

    private readonly FloatingCombatText[] _ring = new FloatingCombatText[Capacity];
    private readonly StatusLevelLabels _levels = new();
    private int _next;
    private bool _left;

    public CombatTextFeed() => Array.Fill(_ring, new FloatingCombatText(default, string.Empty, default, CombatTextKind.Label, Age: LifeSeconds));

    /// <summary>Gets the slot that is <paramref name="index"/> places after the oldest; a dead one is as old as the life.</summary>
    public ref readonly FloatingCombatText FromOldest(int index) => ref _ring[(_next + index) % Capacity];

    /// <summary>
    /// Gets how far in screen pixels the number in <paramref name="slot"/> stands from where it would alone: to the right,
    /// to the left, then further right, each one higher.
    /// </summary>
    public static Vector2 SlotOffset(int slot) => new(
        slot switch
        {
            1 => SlotAside,
            2 => -SlotAside,
            3 => 2f * SlotAside,
            _ => 0f,
        },
        -SlotRise * slot);

    /// <summary>Gets whether <paramref name="text"/> is still on screen.</summary>
    public static bool IsAlive(in FloatingCombatText text) => text.Age < LifeSeconds;

    /// <summary>Gets the kind of a combat event.</summary>
    public static CombatTextKind KindOf(in CombatFeedbackEvent ev) =>
        IsExperiencePopup(in ev) ? CombatTextKind.Xp
        : ev.IsHeal ? CombatTextKind.Heal
        : ev.Label is not null ? CombatTextKind.Label
        : ev.IsLocalVictim ? CombatTextKind.Taken
        : ev.IsCritical ? CombatTextKind.Crit
        : CombatTextKind.Dealt;

    /// <summary>
    /// The colour of a floating combat number or label that is not a status effect pulse: experience, word labels, heals,
    /// critical hits and plain damage, from the <see cref="UiPalette"/> combat tokens.
    /// </summary>
    internal static ColorRgba ColorFor(in CombatFeedbackEvent ev) => KindOf(in ev) switch
    {
        CombatTextKind.Xp => UiPalette.CombatXp,
        CombatTextKind.Heal => UiPalette.CombatHeal,
        CombatTextKind.Label => UiPalette.CombatLabel,
        CombatTextKind.Taken => UiPalette.CombatTaken,
        CombatTextKind.Crit => UiPalette.CombatCritical,
        CombatTextKind.Dealt or _ => UiPalette.CombatDamage,
    };

    /// <summary>Gets whether the event is an experience popup: flagged, or worded as a gain of XP.</summary>
    internal static bool IsExperiencePopup(in CombatFeedbackEvent ev) =>
        ev.IsExperience || (ev.Label is not null && ev.Label.StartsWith('+') && ev.Label.EndsWith(" XP", StringComparison.Ordinal));

    /// <summary>
    /// The floating text of a combat event: its label, or the signed amount. A pulse from a status effect of level II or
    /// higher adds the level numeral ("-3 II"), so a stronger poison reads as stronger (ADR-036 D4).
    /// </summary>
    internal static string ComposeText(in CombatFeedbackEvent ev, StatusLevelLabels levels)
    {
        if (ev.Label is not null)
        {
            return ev.Label;
        }

        int amount = (int)MathF.Ceiling(ev.Amount);
        string text = ev.IsCritical ? $"-{amount}!" : ev.IsHeal ? $"+{amount}" : $"-{amount}";
        return ev.StatusEffectId != 0 && ev.StatusEffectLevel > 1 ? $"{text} {levels.Numeral(ev.StatusEffectLevel)}" : text;
    }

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
            CombatTextKind.Crit => StarHeight,
            CombatTextKind.Dealt or CombatTextKind.Heal or CombatTextKind.Xp or CombatTextKind.Label or _ => HeadHeight,
        };
        Vector2 position = ev.WorldPosition + new Vector2(0f, -height);
        int slot = this.FreeSlot(ev.TargetNetworkId, position);

        // A number beside its target drifts away from the others; the first of a group takes its side in turn.
        _left = !_left;
        float side = slot == 0 ? (_left ? -1f : 1f) : (SlotOffset(slot).X < 0f ? -1f : 1f);
        _ring[_next] = new FloatingCombatText(
            position,
            ComposeText(in ev, _levels),
            color,
            kind,
            side,
            ev.Amount,
            ev.TargetNetworkId,
            ev.StatusEffectId,
            Slot: slot,
            Summed: ev.Label is null);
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
            if (text.Summed && text.TargetNetworkId == ev.TargetNetworkId && text.Kind == kind && text.StatusEffectId == ev.StatusEffectId &&
                text.Age <= MergeSeconds)
            {
                CombatFeedbackEvent sum = ev with { Amount = text.Amount + ev.Amount };
                text = text with { Text = ComposeText(in sum, _levels), Amount = sum.Amount, Age = 0f };
                return true;
            }
        }

        return false;
    }

    // The lowest slot no number that just started over the same target stands in.
    private int FreeSlot(ulong target, Vector2 position)
    {
        int taken = 0;
        for (int i = 0; i < Capacity; i++)
        {
            ref readonly FloatingCombatText text = ref _ring[i];
            if (text.Age >= SlotSeconds)
            {
                continue;
            }

            bool same = target != 0UL && text.TargetNetworkId != 0UL
                ? text.TargetNetworkId == target
                : Vector2.DistanceSquared(text.Position, position) <= SameTargetReach * SameTargetReach;
            if (same)
            {
                taken |= 1 << text.Slot;
            }
        }

        for (int slot = 0; slot < Slots; slot++)
        {
            if ((taken & (1 << slot)) == 0)
            {
                return slot;
            }
        }

        return Slots - 1;
    }
}
