// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Rendering.Hud.Character;

/// <summary>
/// Compact 5-slot active skill bar centered directly above the HP/MP/Stamina vitals cluster (ADR-048).
/// Supports click-to-cast, customizable slot assignment from the Skills tab, cooldown dimming + countdowns,
/// tier-evolved slot borders, and optional user keybinds.
/// </summary>
internal sealed class SkillBarWidget
{
    private const int SlotCount = HudLayout.SkillBarSlotCount;
    private const float SlotSize = HudLayout.SkillBarSlotSize;
    private const float Gap = HudLayout.SkillBarGap;
    private const float Pad = HudLayout.SkillBarPad;

    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly CachedText _tooltipTitle = new();
    private readonly CachedText _tooltipDetail = new();
    private readonly ushort[] _slots = new ushort[SlotCount];

    /// <summary>Optional key label per slot (<c>0..4</c>) injected from <see cref="UiSettings.SkillKeybinds"/>.</summary>
    public string[]? KeyLabels { get; set; }

    /// <summary>Preserved compatibility property; horizontal bar now docks above Vitals in <see cref="HudLayout"/>.</summary>
    public float MinTop { get; set; }

    public bool TryHitTestSkill(
        IWorldCombatView world,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        out ushort skillId,
        bool hideBar = false)
    {
        skillId = 0;
        if (hideBar)
        {
            return false;
        }

        RectangleF frame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight);
        if (!frame.Contains(mousePos))
        {
            return false;
        }

        this.LoadSlots(world);
        float startX = frame.X + Pad;
        float sy = frame.Y + Pad;
        if (mousePos.Y < sy || mousePos.Y > sy + SlotSize)
        {
            return false;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            if (mousePos.X >= sx && mousePos.X <= sx + SlotSize)
            {
                skillId = _slots[i];
                return skillId != 0;
            }
        }

        return false;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        CarbonUiSkin skin,
        IWorldCombatView world,
        int viewportWidth,
        int viewportHeight,
        bool hideBar = false)
    {
        if (hideBar)
        {
            return;
        }

        this.LoadSlots(world);
        RectangleF frame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight);
        skin.DrawCard(spriteBatch, in frame, CarbonUiPalette.BorderOuter, bodyAlpha: 236);

        float startX = frame.X + Pad;
        float sy = frame.Y + Pad;
        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            RectangleF rect = new(sx, sy, SlotSize, SlotSize);
            ushort skillId = _slots[i];
            if (skillId == 0 || !SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? skill))
            {
                skin.DrawSlot(spriteBatch, in rect, CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
                continue;
            }

            byte rank = world.GetSkillRank(skillId);
            if (rank == 0)
            {
                skin.DrawSlot(spriteBatch, in rect, CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
                continue;
            }

            SkillSpec spec = skill.EvaluateRank(rank);
            float cd = world.GetSkillCooldown(skillId);
            bool ready = cd <= 0.02f && world.LocalPlayerMana >= spec.ManaCost && world.LocalPlayerStamina >= spec.StaminaCost;
            ColorRgba border = !ready
                ? CarbonUiPalette.BorderSubtle
                : ResolveTierBorder(spec.VisualTier);
            skin.DrawSlot(spriteBatch, in rect, CarbonUiPalette.CardFill, border);
        }
    }

    public ushort DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool hideBar = false)
    {
        if (hideBar)
        {
            return 0;
        }

        this.LoadSlots(world);
        RectangleF frame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight);
        float startX = frame.X + Pad;
        float sy = frame.Y + Pad;
        SkillDefinition? hoveredDef = null;
        float hoveredX = startX;

        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            RectangleF rect = new(sx, sy, SlotSize, SlotSize);
            ushort skillId = _slots[i];
            if (skillId == 0 || !SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? skill))
            {
                continue;
            }

            if (mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value))
            {
                hoveredDef = skill;
                hoveredX = sx;
            }

            byte rank = world.GetSkillRank(skillId);
            ColorRgba accent = ResolveAccentColor(skill);
            if (rank > 0)
            {
                SkillSpec spec = skill.EvaluateRank(rank);
                float cd = world.GetSkillCooldown(skillId);
                bool hasResources = world.LocalPlayerMana >= spec.ManaCost && world.LocalPlayerStamina >= spec.StaminaCost;
                bool ready = cd <= 0.02f && hasResources;

                DrawSkillGlyph(batch, skill.AnimArchetype, new Vector2(sx + (SlotSize * 0.5f), sy + (SlotSize * 0.45f)), accent, ready, spec.VisualTier);

                // Rank pips along bottom edge
                for (int r = 0; r < rank && r < skill.MaxRank; r++)
                {
                    ColorRgba pipColor = spec.VisualTier >= 3
                        ? new ColorRgba(250, 204, 21, 255)
                        : (spec.VisualTier == 2 ? new ColorRgba(96, 165, 250, 255) : CarbonUiPalette.BorderActive);
                    batch.FillRectangle(new RectangleF(sx + 5f + (r * 5f), sy + SlotSize - 6f, 3.5f, 3f), pipColor);
                }

                // Cooldown dim overlay + rising progress veil
                if (cd > 0.02f && spec.CooldownSeconds > 0.1f)
                {
                    batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), new ColorRgba(8, 10, 16, 145));
                    float frac = Math.Clamp(cd / spec.CooldownSeconds, 0f, 1f);
                    float maskH = (SlotSize - 4f) * frac;
                    batch.FillRectangle(new RectangleF(sx + 2f, sy + SlotSize - 2f - maskH, SlotSize - 4f, maskH), new ColorRgba(12, 16, 26, 185));
                }
                else if (!hasResources)
                {
                    batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), new ColorRgba(10, 12, 22, 130));
                }
            }
            else
            {
                DrawSkillGlyph(batch, skill.AnimArchetype, new Vector2(sx + (SlotSize * 0.5f), sy + (SlotSize * 0.45f)), CarbonUiPalette.TextMuted, ready: false, tier: 1);
            }
        }

        if (hoveredDef is not null)
        {
            const float tipW = 248f;
            const float tipH = 56f;
            float tipX = Math.Clamp(hoveredX + (SlotSize * 0.5f) - (tipW * 0.5f), 12f, viewportWidth - tipW - 12f);
            float tipY = MathF.Max(12f, frame.Y - tipH - 8f);
            RectangleF tipBox = new(tipX, tipY, tipW, tipH);
            batch.FillRectangle(tipBox, CarbonUiPalette.WindowFill);
            batch.DrawRectangle(tipBox, CarbonUiPalette.BorderOuter, 1.4f);
            return hoveredDef.Id;
        }

        return 0;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldCombatView world,
        int viewportWidth,
        int viewportHeight,
        ushort hoveredSkillId,
        bool hideBar = false)
    {
        if (hideBar)
        {
            return;
        }

        this.LoadSlots(world);
        RectangleF frame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight);
        float startX = frame.X + Pad;
        float sy = frame.Y + Pad;
        ColorRgba black = CarbonUiPalette.TextOutline;
        SkillDefinition? hoveredDef = null;
        float hoveredX = startX;

        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            ushort skillId = _slots[i];

            string? keyLabel = this.KeyLabels is not null && i < this.KeyLabels.Length && !string.IsNullOrWhiteSpace(this.KeyLabels[i])
                ? this.KeyLabels[i]
                : null;
            if (!string.IsNullOrEmpty(keyLabel))
            {
                spriteBatch.DrawOutlinedString(
                    font,
                    keyLabel,
                    new Vector2(sx + 4f, sy + 2f),
                    CarbonUiPalette.TextWarm,
                    black,
                    1,
                    0.85f);
            }

            if (skillId == 0 || !SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? skill))
            {
                string slotNum = (i + 1).ToString(CultureInfo.InvariantCulture);
                CarbonUiSkin.DrawCenteredText(spriteBatch, font, slotNum, new RectangleF(sx, sy, SlotSize, SlotSize), new ColorRgba(100, 116, 139, 130), black, 0.9f);
                continue;
            }

            if (skillId == hoveredSkillId)
            {
                hoveredDef = skill;
                hoveredX = sx;
            }

            byte rank = world.GetSkillRank(skillId);
            if (rank == 0)
            {
                continue;
            }

            SkillSpec spec = skill.EvaluateRank(rank);
            float cd = world.GetSkillCooldown(skillId);
            if (cd > 0.05f)
            {
                string cdText = cd >= 10f ? $"{(int)MathF.Ceiling(cd)}" : $"{cd:F1}s";
                CarbonUiSkin.DrawCenteredText(spriteBatch, font, cdText, new RectangleF(sx, sy, SlotSize, SlotSize), CarbonUiPalette.TextPrimary, black, 1.05f);
            }
            else
            {
                spriteBatch.DrawOutlinedString(
                    font,
                    $"{(int)spec.ManaCost}",
                    new Vector2(sx + SlotSize - 19f, sy + SlotSize - 17f),
                    new ColorRgba(125, 211, 252, 235),
                    black,
                    1,
                    0.85f);
            }
        }

        if (hoveredDef is not null)
        {
            byte rank = world.GetSkillRank(hoveredDef.Id);
            byte effectiveRank = rank > 0 ? rank : (byte)1;
            SkillSpec hoveredSpec = hoveredDef.EvaluateRank(effectiveRank);
            const float tipW = 248f;
            const float tipH = 56f;
            float tipX = Math.Clamp(hoveredX + (SlotSize * 0.5f) - (tipW * 0.5f), 12f, viewportWidth - tipW - 12f);
            float tipY = MathF.Max(12f, frame.Y - tipH - 8f);

            string skillName = _skillNames.Text(hoveredDef.Code, hoveredDef.DisplayName);
            string title = CarbonUiSkin.TruncateToWidth(
                font,
                rank > 0 ? _tooltipTitle.Format("hud.skills.bar_title", new TextArg("name", skillName), new TextArg("rank", rank)) : skillName,
                tipW - 18f,
                1f);
            spriteBatch.DrawOutlinedString(font, title, new Vector2(tipX + 9f, tipY + 8f), CarbonUiPalette.TextWarm, black, 1, 1f);
            string costLine = rank > 0
                ? _tooltipDetail.Format(
                    "hud.skills.cost",
                    new TextArg("mp", (int)hoveredSpec.ManaCost),
                    new TextArg("sta", (int)hoveredSpec.StaminaCost),
                    new TextArg("cd", hoveredSpec.CooldownSeconds, decimals: 1))
                : _skillSummaries.Text(hoveredDef.Code, hoveredDef.Summary);
            spriteBatch.DrawOutlinedString(font, CarbonUiSkin.TruncateToWidth(font, costLine, tipW - 18f, 1f), new Vector2(tipX + 9f, tipY + 30f), CarbonUiPalette.TextMuted, black, 1, 1f);
        }
    }

    internal static void DrawSkillGlyph(GeometryBatch batch, SkillAnimArchetype anim, Vector2 center, ColorRgba accent, bool ready, byte tier = 1)
    {
        byte alpha = ready ? (byte)245 : (byte)135;
        ColorRgba col = accent.WithAlpha(alpha);
        ColorRgba core = tier >= 3
            ? new ColorRgba(254, 240, 138, alpha)
            : new ColorRgba(248, 250, 252, ready ? (byte)220 : (byte)110);

        switch (anim)
        {
            case SkillAnimArchetype.SpinSlash:
                batch.DrawCircle(center, 11.5f, col, 16, 2.3f);
                batch.DrawCircle(center, 6.2f, core, 12, 1.5f);
                batch.DrawLine(center - new Vector2(10.5f, -5.5f), center + new Vector2(10.5f, 5.5f), core, 2.0f);
                break;

            case SkillAnimArchetype.ArcaneWave:
                Vector2 tTop = center + new Vector2(0f, -12.5f);
                Vector2 tRight = center + new Vector2(11.5f, 9f);
                Vector2 tLeft = center + new Vector2(-11.5f, 9f);
                batch.FillTriangle(tTop, tRight, tLeft, col.WithAlpha((byte)(alpha * 0.65f)));
                batch.DrawLine(tTop, tRight, core, 1.8f);
                batch.DrawLine(tRight, tLeft, core, 1.8f);
                batch.DrawLine(tLeft, tTop, core, 1.8f);
                batch.FillCircle(center + new Vector2(0f, 1f), 3.4f, core, 10);
                break;

            case SkillAnimArchetype.EarthSlam:
                batch.FillRectangle(new RectangleF(center.X - 11f, center.Y + 4f, 22f, 5f), col);
                batch.DrawLine(center + new Vector2(-8f, -10f), center + new Vector2(0f, 4f), core, 2.3f);
                batch.DrawLine(center + new Vector2(8f, -10f), center + new Vector2(0f, 4f), core, 2.3f);
                batch.DrawCircle(center + new Vector2(0f, 4f), 9f, col.WithAlpha((byte)(alpha * 0.7f)), 12, 1.4f);
                break;

            case SkillAnimArchetype.ShadowDash:
                batch.FillTriangle(center + new Vector2(-12f, 7f), center + new Vector2(12f, -9f), center + new Vector2(3f, 8f), col);
                batch.DrawLine(center + new Vector2(-12f, 0f), center + new Vector2(6f, -10f), core, 2.0f);
                batch.DrawLine(center + new Vector2(-8f, 9f), center + new Vector2(10f, -2f), core, 1.6f);
                break;

            case SkillAnimArchetype.VolleyShot:
                for (int b = -1; b <= 1; b++)
                {
                    float ang = b * 0.34f;
                    Vector2 dir = new(MathF.Cos(ang - 0.6f), MathF.Sin(ang - 0.6f));
                    batch.DrawLine(center - (dir * 9f), center + (dir * 10f), b == 0 ? core : col, 1.9f);
                }
                break;

            case SkillAnimArchetype.FlameBurst:
                batch.FillCircle(center + new Vector2(0f, 2f), 8.5f, col.WithAlpha((byte)(alpha * 0.8f)), 14);
                batch.FillTriangle(center + new Vector2(-7f, 2f), center + new Vector2(0f, -13f), center + new Vector2(7f, 2f), col);
                batch.FillCircle(center + new Vector2(0f, 2f), 4f, core, 10);
                break;

            case SkillAnimArchetype.LightningStrike:
                batch.DrawLine(center + new Vector2(3f, -13f), center + new Vector2(-5f, -1f), col, 2.6f);
                batch.DrawLine(center + new Vector2(-5f, -1f), center + new Vector2(5f, 1f), core, 2.4f);
                batch.DrawLine(center + new Vector2(5f, 1f), center + new Vector2(-3f, 13f), col, 2.6f);
                break;

            case SkillAnimArchetype.GuardAegis:
                batch.FillCircle(center, 9.5f, col.WithAlpha((byte)(alpha * 0.45f)), 14);
                batch.DrawCircle(center, 10.5f, core, 16, 2.0f);
                batch.FillRectangle(new RectangleF(center.X - 2.2f, center.Y - 6.5f, 4.4f, 13f), core);
                batch.FillRectangle(new RectangleF(center.X - 6.5f, center.Y - 2.2f, 13f, 4.4f), core);
                break;

            case SkillAnimArchetype.SelfAura:
            default:
                batch.DrawCircle(center, 10.5f, col, 14, 1.8f);
                batch.FillRectangle(new RectangleF(center.X - 2.2f, center.Y - 7.5f, 4.4f, 15f), core);
                batch.FillRectangle(new RectangleF(center.X - 7.5f, center.Y - 2.2f, 15f, 4.4f), core);
                break;
        }
    }

    internal static ColorRgba ResolveAccentColor(SkillDefinition skill)
    {
        if (!string.IsNullOrEmpty(skill.AccentHex) &&
            skill.AccentHex.Length == 7 &&
            skill.AccentHex[0] == '#' &&
            byte.TryParse(skill.AccentHex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
            byte.TryParse(skill.AccentHex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
            byte.TryParse(skill.AccentHex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
        {
            return new ColorRgba(r, g, b, 255);
        }

        return CarbonUiPalette.BorderActive;
    }

    private static ColorRgba ResolveTierBorder(byte tier) => tier switch
    {
        >= 3 => new ColorRgba(250, 204, 21, 255),
        2 => new ColorRgba(168, 85, 247, 255),
        _ => CarbonUiPalette.BorderActive,
    };

    private void LoadSlots(IWorldCombatView world) => world.CopyEquippedSkillSlots(_slots);
}
