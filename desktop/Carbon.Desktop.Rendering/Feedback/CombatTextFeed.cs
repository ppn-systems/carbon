// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Rendering.Overlays;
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
    // Numbers of one target that start within this stand in one column, each a line over the last.
    private const float SlotSeconds = 0.25f;
    // World units within which two numbers without a known target are over the same one.
    private const float SameTargetSpan = 24f;

    private readonly FloatingCombatText[] _ring = new FloatingCombatText[Capacity];
    private readonly StatusLevelLabels _levels = new();
    private int _next;
    private bool _left;

    public CombatTextFeed() => this.Forget();

    /// <summary>Drops every text on screen.</summary>
    public void Forget()
    {
        Array.Fill(_ring, new FloatingCombatText(default, string.Empty, default, CombatTextKind.Label, Age: LifeSeconds));
        _next = 0;
    }

    /// <summary>Gets the slot that is <paramref name="index"/> places after the oldest; a dead one is as old as the life.</summary>
    public ref readonly FloatingCombatText FromOldest(int index) => ref _ring[(_next + index) % Capacity];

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

        string amount = GameText.Numbers.Quantity((long)MathF.Ceiling(ev.Amount));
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

        // A number alone takes its side in turn; one that joins a column starts where it did and drifts as it does.
        _left = !_left;
        float side = _left ? -1f : 1f;
        float lift = this.Stack(ev.TargetNetworkId, CombatTextMotion.SizeOf(kind, ev.StatusEffectId), ref position, ref side);
        _ring[_next] = new FloatingCombatText(
            position,
            ComposeText(in ev, _levels),
            color,
            kind,
            side,
            ev.Amount,
            ev.TargetNetworkId,
            ev.StatusEffectId,
            Lift: lift,
            Summed: ev.Label is null,
            OnHero: ev.IsLocalVictim);
        _next = (_next + 1) % Capacity;
    }

    /// <summary>Gives the text <paramref name="index"/> places after the oldest its place by its figure.</summary>
    public void Place(int index, Vector2 position, NumberStand stand)
    {
        ref FloatingCombatText text = ref _ring[(_next + index) % Capacity];
        text = text with { Position = position, Stand = stand };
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

    // How far in layout units a new number starts above its place: a line over whatever just started on the same
    // target. Those it joins fall behind it or keep their distance, so the column never closes up.
    private float Stack(ulong target, CombatNumberSize size, ref Vector2 position, ref float side)
    {
        float lift = 0f;
        Vector2 start = position;
        for (int i = 0; i < Capacity; i++)
        {
            ref readonly FloatingCombatText text = ref _ring[i];
            if (text.Age >= SlotSeconds)
            {
                continue;
            }

            bool same = target != 0UL && text.TargetNetworkId != 0UL
                ? text.TargetNetworkId == target
                : Vector2.DistanceSquared(text.Position, start) <= SameTargetSpan * SameTargetSpan;
            if (same)
            {
                float line = 0.5f * (CombatTextMotion.LineOf(size) + CombatTextMotion.LineOf(CombatTextMotion.SizeOf(in text)));
                lift = MathF.Min(lift, text.Lift + CombatTextMotion.Offset(text.Kind, text.Age, text.Side, reduceMotion: false).Y - line);
                position = text.Position;
                side = text.Side;
            }
        }

        return lift;
    }
}
