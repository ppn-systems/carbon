// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Draws what stands over one slot of the skill bar: its icon, its wait or lack, and its short answers.</summary>
internal static class SkillSlotPainter
{
    private const float SlotSize = HudBarLayout.SkillBarSlotSize;

    /// <summary>The icons are drawn for a 34 unit slot.</summary>
    private const float GlyphScale = SlotSize / 34f;

    private const float LackBar = 3f;

    // Over the icon of a waiting slot, so that it shows at 35 % of itself.
    private static readonly ColorRgba s_waitingDim = new(8, 10, 18, 166);

    // The sweep over that: light, since the dim already carries the wait.
    private static readonly ColorRgba s_waitingSweep = new(6, 8, 14, 64);

    // The hand of the sweep, quieter than the number it passes under.
    private static readonly ColorRgba s_waitingHand = new(125, 211, 252, 120);

    private static readonly ColorRgba s_track = new(255, 255, 255, 30);

    /// <summary>Where the icon of the skill in <paramref name="slot"/> is centred.</summary>
    internal static Vector2 IconCenter(in RectangleF slot) => new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));

    public static void Draw(
        GeometryBatch batch, in RectangleF rect, SkillDefinition skill, byte tier, in SkillSlotReading reading, Vector2 sink, float white)
    {
        ColorRgba accent = SkillGlyphRenderer.ResolveAccentColor(skill);
        bool bright = reading.State is SkillSlotState.Ready or SkillSlotState.Waiting;
        SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, IconCenter(in rect) + sink, accent, bright, tier, GlyphScale, white);

        RectangleF veil = new(rect.X + 1f, rect.Y + 1f, SlotSize - 2f, SlotSize - 2f);
        switch (reading.State)
        {
            case SkillSlotState.Waiting:
                batch.FillRectangle(in veil, s_waitingDim);
                if (reading.Share > 0f)
                {
                    CooldownSweep.Draw(batch, in veil, reading.Share, s_waitingSweep, s_waitingHand);
                }

                break;
            case SkillSlotState.Locked:
                batch.FillRectangle(in veil, UiPalette.UnreadyDim);
                CooldownSweep.Draw(batch, in veil, reading.Share, UiPalette.CastLockVeil);
                break;
            case SkillSlotState.LacksMana:
            case SkillSlotState.LacksStamina:
                RectangleF track = new(veil.X, veil.Bottom - LackBar, veil.Width, LackBar);
                batch.FillRectangle(in track, s_track);
                batch.FillRectangle(
                    new RectangleF(track.X, track.Y, MathF.Round(track.Width * reading.Share), track.Height),
                    reading.State == SkillSlotState.LacksMana ? UiPalette.MpFill : UiPalette.StaminaFill);
                break;
            case SkillSlotState.Ready:
            default:
                break;
        }
    }

    /// <summary>Gets the mana cost as the slot writes it: a percent of the pool, or a flat amount.</summary>
    public static ReadOnlySpan<char> ManaCost(in SkillSpec spec, Span<char> buffer)
    {
        int percent = (int)MathF.Round(spec.ManaCostPercent * 100f);
        if (percent > 0)
        {
            int written = GameText.Numbers.Quantity(percent, buffer);
            if (written > 0 && written < buffer.Length)
            {
                buffer[written] = '%';
                return buffer[..(written + 1)];
            }

            return [];
        }

        return buffer[..GameText.Numbers.Quantity((int)spec.ManaCost, buffer)];
    }
}
