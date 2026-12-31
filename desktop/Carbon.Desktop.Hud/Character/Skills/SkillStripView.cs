// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Draws the nine slots of the skill bar under the skill window's wall and page.</summary>
internal sealed class SkillStripView
{
    private readonly IWorldCombatView _combat;

    internal SkillStripView(IWorldCombatView combat) => _combat = combat;

    private static readonly ColorRgba s_veil = new(10, 12, 22, 150);
    private static readonly ColorRgba s_empty = new(255, 255, 255, 14);
    private static readonly ColorRgba s_emptyEdge = new(255, 255, 255, 40);
    private static readonly ColorRgba s_offered = UiPalette.Ember.WithAlphaFactor(0.5f);
    private static readonly ColorRgba s_keyGround = new(10, 12, 22, 215);

    private const float KeyScale = 0.72f;
    private const float KeyLeft = 3f;
    private const float KeyTop = 1f;

    /// <summary>
    /// Draws the strip. An empty slot has a ground and an edge of its own; while the chosen skill may be put in a slot
    /// (<paramref name="open"/>), the empty ones are edged in faded ember and the one under the pointer in full ember.
    /// </summary>
    public void DrawSkin(in HudWindowFrame f, in SkillWindowLayout layout, SkillBook book, ushort[] equipped, bool open)
    {
        RectangleF strip = layout.Strip;
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, in strip);
        for (int i = 0; i < HudBarLayout.SkillBarSlotCount; i++)
        {
            RectangleF slot = layout.BarSlot(i);
            bool hover = open && f.Mouse is { } at && slot.Contains(at);
            bool empty = book.Find(equipped[i]) is null;
            UiRow.Draw(f.SpriteBatch, f.Skin, in slot, hover);
            if (empty)
            {
                f.Skin.DrawFill(f.SpriteBatch, in slot, s_empty);
                f.Skin.DrawRing(f.SpriteBatch, in slot, 1f, open ? s_offered : s_emptyEdge);
            }

            if (hover)
            {
                f.Skin.DrawRing(f.SpriteBatch, in slot, 2f, UiPalette.Ember);
            }
        }
    }

    public void DrawGeometry(in HudWindowFrame f, in SkillWindowLayout layout, SkillBook book, ushort[] equipped, bool open)
    {
        for (int i = 0; i < HudBarLayout.SkillBarSlotCount; i++)
        {
            RectangleF slot = layout.BarSlot(i);
            if (book.Find(equipped[i]) is { } skill)
            {
                byte rank = _combat.Growth.GetSkillRank(skill.Id);
                Vector2 center = new(slot.X + MathF.Round(slot.Width * 0.5f), slot.Y + MathF.Round(slot.Height * 0.5f));
                SkillGlyphRenderer.Draw(
                    f.Geometry, skill.AnimArchetype, center, SkillGlyphRenderer.ResolveAccentColor(skill), rank > 0,
                    SkillDefinition.ResolveTier(Math.Max((byte)1, rank)), layout.Scale);

                // A skill on the bar is dimmed while the chosen one cannot be put there; an empty slot has nothing to dim.
                if (!open)
                {
                    f.Geometry.FillRectangle(in slot, s_veil);
                }

                // The icon fills the slot: the key's name stands on a small ground of its own over it.
                RectangleF key = KeyGround(f.Fonts.Numeric, in slot, i);
                f.Geometry.FillRectangle(in key, s_keyGround);
            }
        }
    }

    public void DrawText(in HudWindowFrame f, in SkillWindowLayout layout, ushort[] equipped)
    {
        RectangleF strip = layout.Strip;
        float left = strip.X + layout.Units(UiMetrics.Space3);
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, GameText.Get("hud.skills.strip"), new Vector2(left, strip.Y + MathF.Round(strip.Height * 0.5f) - 9f),
            layout.BarSlot(0).X - left - UiMetrics.Space2, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        for (int i = 0; i < HudBarLayout.SkillBarSlotCount; i++)
        {
            RectangleF slot = layout.BarSlot(i);
            f.SpriteBatch.DrawOutlinedString(
                f.Fonts.Numeric, KeyName(i), new Vector2(slot.X + KeyLeft, slot.Y + KeyTop), equipped[i] != 0 ? UiPalette.TextWarm : UiPalette.TextMuted,
                UiPalette.TextOutline, KeyScale);
        }
    }

    // From the slot's corner to just past the key's name.
    private static RectangleF KeyGround(BitmapFont font, in RectangleF slot, int index)
    {
        TextMeasureOutcome size = font.MeasureString(KeyName(index), TextLayoutOptions.Default, KeyScale);
        return new RectangleF(slot.X, slot.Y, MathF.Ceiling(size.Width) + (KeyLeft * 2f), MathF.Ceiling(size.Height) + KeyTop);
    }

    /// <summary>Gets the name of the key of <paramref name="slot"/>, as the bar on the HUD writes it.</summary>
    internal static string KeyName(int slot) => GameText.CompactKeyName(GameAction.Skill1 + slot);
}
