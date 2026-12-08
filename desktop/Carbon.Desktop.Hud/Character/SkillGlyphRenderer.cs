// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Renders vector skill icons and resolves accent colors for active and passive skills.
/// </summary>
internal static class SkillGlyphRenderer
{
    internal static ColorRgba ResolveAccentColor(SkillDefinition skill) =>
        NineSliceUiSkin.ParseHexColor(skill.AccentHex, UiPalette.BorderActive);

    internal static void Draw(
        GeometryBatch batch,
        SkillAnimationArchetype anim,
        Vector2 center,
        ColorRgba accent,
        bool ready,
        byte tier = 1,
        float scale = 1f)
    {
        byte alpha = ready ? (byte)245 : (byte)135;
        ColorRgba col = accent.WithAlpha(alpha);
        ColorRgba core = tier >= 3
            ? new ColorRgba(254, 240, 138, alpha)
            : new ColorRgba(248, 250, 252, ready ? (byte)220 : (byte)110);

        switch (anim)
        {
            case SkillAnimationArchetype.SpinSlash:
                batch.DrawCircle(center, 11.5f * scale, col, 16, 2.3f * scale);
                batch.DrawCircle(center, 6.2f * scale, core, 12, 1.5f * scale);
                batch.DrawLine(center - (new Vector2(10.5f, -5.5f) * scale), center + (new Vector2(10.5f, 5.5f) * scale), core, 2.0f * scale);
                break;

            case SkillAnimationArchetype.ArcaneWave:
                Vector2 tTop = center + (new Vector2(0f, -12.5f) * scale);
                Vector2 tRight = center + (new Vector2(11.5f, 9f) * scale);
                Vector2 tLeft = center + (new Vector2(-11.5f, 9f) * scale);
                batch.FillTriangle(tTop, tRight, tLeft, col.WithAlpha((byte)(alpha * 0.65f)));
                batch.DrawLine(tTop, tRight, core, 1.8f * scale);
                batch.DrawLine(tRight, tLeft, core, 1.8f * scale);
                batch.DrawLine(tLeft, tTop, core, 1.8f * scale);
                batch.FillCircle(center + (new Vector2(0f, 1f) * scale), 3.4f * scale, core, 10);
                break;

            case SkillAnimationArchetype.EarthSlam:
                batch.FillRectangle(new RectangleF(center.X - (11f * scale), center.Y + (4f * scale), 22f * scale, 5f * scale), col);
                batch.DrawLine(center + (new Vector2(-8f, -10f) * scale), center + (new Vector2(0f, 4f) * scale), core, 2.3f * scale);
                batch.DrawLine(center + (new Vector2(8f, -10f) * scale), center + (new Vector2(0f, 4f) * scale), core, 2.3f * scale);
                batch.DrawCircle(center + (new Vector2(0f, 4f) * scale), 9f * scale, col.WithAlpha((byte)(alpha * 0.7f)), 12, 1.4f * scale);
                break;

            case SkillAnimationArchetype.ShadowDash:
                batch.FillTriangle(center + (new Vector2(-12f, 7f) * scale), center + (new Vector2(12f, -9f) * scale), center + (new Vector2(3f, 8f) * scale), col);
                batch.DrawLine(center + (new Vector2(-12f, 0f) * scale), center + (new Vector2(6f, -10f) * scale), core, 2.0f * scale);
                batch.DrawLine(center + (new Vector2(-8f, 9f) * scale), center + (new Vector2(10f, -2f) * scale), core, 1.6f * scale);
                break;

            case SkillAnimationArchetype.VolleyShot:
                for (int b = -1; b <= 1; b++)
                {
                    float ang = b * 0.34f;
                    Vector2 dir = new(MathF.Cos(ang - 0.6f), MathF.Sin(ang - 0.6f));
                    batch.DrawLine(center - (dir * (9f * scale)), center + (dir * (10f * scale)), b == 0 ? core : col, 1.9f * scale);
                }
                break;

            case SkillAnimationArchetype.FlameBurst:
                batch.FillCircle(center + (new Vector2(0f, 2f) * scale), 8.5f * scale, col.WithAlpha((byte)(alpha * 0.8f)), 14);
                batch.FillTriangle(center + (new Vector2(-7f, 2f) * scale), center + (new Vector2(0f, -13f) * scale), center + (new Vector2(7f, 2f) * scale), col);
                batch.FillCircle(center + (new Vector2(0f, 2f) * scale), 4f * scale, core, 10);
                break;

            case SkillAnimationArchetype.LightningStrike:
                batch.DrawLine(center + (new Vector2(3f, -13f) * scale), center + (new Vector2(-5f, -1f) * scale), col, 2.6f * scale);
                batch.DrawLine(center + (new Vector2(-5f, -1f) * scale), center + (new Vector2(5f, 1f) * scale), core, 2.4f * scale);
                batch.DrawLine(center + (new Vector2(5f, 1f) * scale), center + (new Vector2(-3f, 13f) * scale), col, 2.6f * scale);
                break;

            case SkillAnimationArchetype.GuardAegis:
                batch.FillCircle(center, 9.5f * scale, col.WithAlpha((byte)(alpha * 0.45f)), 14);
                batch.DrawCircle(center, 10.5f * scale, core, 16, 2.0f * scale);
                batch.FillRectangle(new RectangleF(center.X - (2.2f * scale), center.Y - (6.5f * scale), 4.4f * scale, 13f * scale), core);
                batch.FillRectangle(new RectangleF(center.X - (6.5f * scale), center.Y - (2.2f * scale), 13f * scale, 4.4f * scale), core);
                break;

            case SkillAnimationArchetype.UnarmedFist:
                batch.FillCircle(center + (new Vector2(0f, -1f) * scale), 7.5f * scale, col.WithAlpha((byte)(alpha * 0.8f)), 12);
                batch.DrawCircle(center + (new Vector2(0f, -1f) * scale), 8.2f * scale, core, 12, 1.8f * scale);
                batch.FillRectangle(new RectangleF(center.X - (5f * scale), center.Y + (4f * scale), 10f * scale, 4.2f * scale), core);
                break;

            case SkillAnimationArchetype.BladeEdge:
                batch.DrawLine(center + (new Vector2(-9f, 9f) * scale), center + (new Vector2(10f, -10f) * scale), core, 2.8f * scale);
                batch.DrawLine(center + (new Vector2(-9f, 2f) * scale), center + (new Vector2(-2f, 9f) * scale), col, 2.2f * scale);
                break;

            case SkillAnimationArchetype.StaffFocus:
                batch.DrawLine(center + (new Vector2(-6f, 11f) * scale), center + (new Vector2(4f, -4f) * scale), col, 2.2f * scale);
                batch.FillCircle(center + (new Vector2(5.5f, -6.5f) * scale), 4.5f * scale, core, 12);
                batch.DrawCircle(center + (new Vector2(5.5f, -6.5f) * scale), 7f * scale, col, 12, 1.4f * scale);
                break;

            case SkillAnimationArchetype.BowString:
                batch.DrawLine(center + (new Vector2(-5f, -11f) * scale), center + (new Vector2(-5f, 11f) * scale), col, 1.5f * scale);
                batch.DrawLine(center + (new Vector2(-5f, -11f) * scale), center + (new Vector2(4f, 0f) * scale), core, 2.2f * scale);
                batch.DrawLine(center + (new Vector2(4f, 0f) * scale), center + (new Vector2(-5f, 11f) * scale), core, 2.2f * scale);
                batch.DrawLine(center + (new Vector2(-7f, 0f) * scale), center + (new Vector2(10f, 0f) * scale), core, 1.8f * scale);
                break;

            case SkillAnimationArchetype.AxeCleaver:
                batch.DrawLine(center + (new Vector2(-6f, 11f) * scale), center + (new Vector2(5f, -8f) * scale), col, 2.2f * scale);
                batch.FillTriangle(center + (new Vector2(1f, -9f) * scale), center + (new Vector2(10f, -5f) * scale), center + (new Vector2(3f, 2f) * scale), core);
                break;

            case SkillAnimationArchetype.PickaxeStrike:
                batch.DrawLine(center + (new Vector2(-5f, 11f) * scale), center + (new Vector2(3f, -6f) * scale), col, 2.2f * scale);
                batch.DrawLine(center + (new Vector2(-6f, -8f) * scale), center + (new Vector2(9f, -4f) * scale), core, 2.6f * scale);
                break;

            case SkillAnimationArchetype.SelfAura:
            default:
                batch.DrawCircle(center, 10.5f * scale, col, 14, 1.8f * scale);
                batch.FillRectangle(new RectangleF(center.X - (2.2f * scale), center.Y - (7.5f * scale), 4.4f * scale, 15f * scale), core);
                batch.FillRectangle(new RectangleF(center.X - (7.5f * scale), center.Y - (2.2f * scale), 15f * scale, 4.4f * scale), core);
                break;
        }
    }
}
