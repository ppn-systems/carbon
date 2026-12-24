// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>The floating combat texts on screen: a fixed ring, so a flood of hits overwrites the oldest and allocates nothing.</summary>
internal sealed class CombatTextFeed
{
    /// <summary>Most texts alive at once.</summary>
    public const int Capacity = 48;

    private readonly FloatingCombatText[] _ring = new FloatingCombatText[Capacity];
    private int _next;

    /// <summary>Gets the slot that is <paramref name="index"/> places after the oldest; dead slots have no time left.</summary>
    public ref readonly FloatingCombatText FromOldest(int index) => ref _ring[(_next + index) % Capacity];

    /// <summary>Adds a text, over the oldest when the ring is full.</summary>
    public void Add(in FloatingCombatText text)
    {
        _ring[_next] = text;
        _next = (_next + 1) % Capacity;
    }

    /// <summary>Gets how many experience popups appeared a moment ago, so the next one can step aside.</summary>
    public int RecentExperienceCount()
    {
        int count = 0;
        for (int i = 0; i < Capacity; i++)
        {
            if (_ring[i].RemainingSeconds > 0.65f && _ring[i].Color.Equals(UiPalette.CombatXp))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Lets every text rise and age by <paramref name="dt"/> seconds.</summary>
    public void Update(float dt)
    {
        for (int i = 0; i < Capacity; i++)
        {
            ref FloatingCombatText text = ref _ring[i];
            if (text.RemainingSeconds > 0f)
            {
                text = text with
                {
                    Position = text.Position + new Vector2(0f, -26f * dt),
                    RemainingSeconds = MathF.Max(0f, text.RemainingSeconds - dt),
                };
            }
        }
    }
}
