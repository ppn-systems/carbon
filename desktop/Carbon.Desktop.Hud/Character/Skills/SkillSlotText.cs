// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Writes over one slot of the skill bar: its key or its wait, and what its skill costs.</summary>
internal static class SkillSlotText
{
    /// <summary>Scale of the one number of a waiting slot.</summary>
    private const float NumberScale = 1.15f;

    public static void DrawKeyOrWait(SpriteBatch spriteBatch, BitmapFont font, in RectangleF rect, float cooldown, int slot)
    {
        Span<char> buffer = stackalloc char[16];
        ReadOnlySpan<char> wait = SkillSlotFace.Number(cooldown, buffer);
        if (!wait.IsEmpty)
        {
            UiText.DrawCenteredText(spriteBatch, font, wait, in rect, UiPalette.TextPrimary, UiPalette.TextOutline, NumberScale);
            return;
        }

        string key = GameText.CompactKeyName(GameAction.Skill1 + slot);
        if (!string.IsNullOrEmpty(key))
        {
            spriteBatch.DrawOutlinedString(font, key, new Vector2(rect.X + 3f, rect.Y + 2f), UiPalette.TextWarm, UiPalette.TextOutline, 0.72f);
        }
    }

    /// <summary>Writes the mana cost, muted when a pool is short of it.</summary>
    public static void DrawCost(SpriteBatch spriteBatch, BitmapFont font, in RectangleF rect, in SkillSpec spec, bool lacks)
    {
        Span<char> buffer = stackalloc char[16];
        ReadOnlySpan<char> cost = SkillSlotPainter.ManaCost(in spec, buffer);
        float width = font.MeasureString(cost, scale: 1f).Width;
        spriteBatch.DrawOutlinedString(
            font, cost, new Vector2(rect.X + rect.Width - width - 2.5f, rect.Y + rect.Height - 15f),
            lacks ? UiPalette.TextMuted : UiPalette.ManaText, UiPalette.TextOutline, 1f);
    }
}
