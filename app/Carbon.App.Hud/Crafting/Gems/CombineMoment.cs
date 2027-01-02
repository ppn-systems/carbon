// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// Notices a combination in the bag (ADR-226): more of a kind at a level and fewer below it. It keeps the highest gem that
/// was made and when; the page plays the moment from there.
/// </summary>
internal sealed class CombineMoment
{
    private readonly int[] _held = new int[Gem.Kinds * Gem.Levels];
    private bool _seen;

    /// <summary>Gets the gem that was made; no gem when nothing was.</summary>
    public Gem Made { get; private set; }

    /// <summary>Gets when it was made, in seconds of the window.</summary>
    public double At { get; private set; }

    /// <summary>Gets whether the gems of a combination are still on their way.</summary>
    public bool IsPlaying(double now) => this.Made.IsValid && now - this.At < GemMotion.RunSeconds + GemMotion.LightSeconds;

    public void Forget()
    {
        _seen = false;
        this.Made = default;
    }

    public void Watch(ItemRules rules, ReadOnlySpan<ItemSlot> slots, double now)
    {
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            bool fewerBelow = false;
            for (int level = 1; level <= Gem.Levels; level++)
            {
                int index = (kind * Gem.Levels) + level - 1;
                int count = CombineBag.Count(rules, slots, Gem.Of((GemKind)kind, level));
                if (_seen && count > _held[index] && fewerBelow)
                {
                    (this.Made, this.At) = (Gem.Of((GemKind)kind, level), now);
                }

                fewerBelow |= count < _held[index];
                _held[index] = count;
            }
        }

        _seen = true;
    }
}
