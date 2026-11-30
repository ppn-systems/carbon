// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Rendering.Hud.Character;

/// <summary>
/// Compact active skill bar (up to 9 slots) docked flush at the bottom-left edge of the HUD (ADR-048).
/// Renders ONLY slots that have an unlocked skill assigned (empty slots remain hidden).
/// </summary>
internal sealed class SkillBarWidget
{
    private const int SlotCount = HudLayout.SkillBarSlotCount;
    private const float SlotSize = HudLayout.SkillBarSlotSize;

    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly CachedText _tooltipTitle = new();
    private readonly CachedText _tooltipDetail = new();
    private readonly ushort[] _slots = new ushort[SlotCount];
    private readonly int[] _visibleSlotIndices = new int[SlotCount];
    private readonly ushort[] _visibleSkillIds = new ushort[SlotCount];

    /// <summary>Optional key label per slot (<c>0..8</c>) injected from <see cref="UiSettings.SkillKeybinds"/>.</summary>
    public string[]? KeyLabels { get; set; }

    /// <summary>Preserved compatibility property; bar docks flush bottom-left in <see cref="HudLayout"/>.</summary>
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

        int visibleCount = this.LoadVisibleSlots(world);
        if (visibleCount == 0)
        {
            return false;
        }

        RectangleF frame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleCount);
        if (!frame.Contains(mousePos))
        {
            return false;
        }

        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            if (rect.Contains(mousePos))
            {
                skillId = _visibleSkillIds[i];
                return true;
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

        int visibleCount = this.LoadVisibleSlots(world);
        if (visibleCount == 0)
        {
            return;
        }

        RectangleF frame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleCount);
        skin.DrawCard(spriteBatch, in frame, CarbonUiPalette.BorderOuter, bodyAlpha: 236);

        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            ushort skillId = _visibleSkillIds[i];
            SkillDefinition skill = SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? found) ? found : null!;
            byte rank = world.GetSkillRank(skillId);
            SkillSpec spec = skill.EvaluateRank(rank);
            float cd = world.GetSkillCooldown(skillId);
            float manaCost = spec.ComputeManaCost(world.LocalPlayerMaxMana);
            float staminaCost = spec.ComputeStaminaCost(world.LocalPlayerMaxStamina);
            bool ready = cd <= 0.02f && world.LocalPlayerMana >= manaCost && world.LocalPlayerStamina >= staminaCost;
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

        int visibleCount = this.LoadVisibleSlots(world);
        if (visibleCount == 0)
        {
            return 0;
        }

        RectangleF frame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleCount);
        SkillDefinition? hoveredDef = null;
        float hoveredX = frame.X;

        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            float sx = rect.X;
            float sy = rect.Y;
            ushort skillId = _visibleSkillIds[i];
            SkillDefinition skill = SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? found) ? found : null!;

            if (mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value))
            {
                hoveredDef = skill;
                hoveredX = sx;
            }

            byte rank = world.GetSkillRank(skillId);
            ColorRgba accent = ResolveAccentColor(skill);
            SkillSpec spec = skill.EvaluateRank(rank);
            float cd = world.GetSkillCooldown(skillId);
            float gcdRem = world.SkillActionLockRemaining;
            float gcdDur = MathF.Max(0.1f, world.SkillActionLockDuration);
            float manaCost = spec.ComputeManaCost(world.LocalPlayerMaxMana);
            float staminaCost = spec.ComputeStaminaCost(world.LocalPlayerMaxStamina);
            bool hasResources = world.LocalPlayerMana >= manaCost && world.LocalPlayerStamina >= staminaCost;
            bool ready = cd <= 0.02f && gcdRem <= 0.02f && hasResources;

            DrawSkillGlyph(batch, skill.AnimArchetype, new Vector2(sx + (SlotSize * 0.5f), sy + (SlotSize * 0.44f)), accent, ready, spec.VisualTier);

            // Compact rank pips tucked bottom-left below icon, leaving bottom-right clear for mana cost %.
            for (int r = 0; r < rank && r < skill.MaxRank; r++)
            {
                ColorRgba pipColor = spec.VisualTier >= 3
                    ? new ColorRgba(250, 204, 21, 255)
                    : (spec.VisualTier == 2 ? new ColorRgba(96, 165, 250, 255) : CarbonUiPalette.BorderActive);
                batch.FillRectangle(new RectangleF(sx + 3.5f + (r * 3.5f), sy + SlotSize - 5f, 2.5f, 2f), pipColor);
            }

            // Cooldown dim overlay + rising progress veil (or shared cast-lock GCD sweep across other skills)
            if (cd > 0.02f && spec.CooldownSeconds > 0.1f)
            {
                batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), new ColorRgba(8, 10, 16, 145));
                float frac = Math.Clamp(cd / spec.CooldownSeconds, 0f, 1f);
                float maskH = (SlotSize - 4f) * frac;
                batch.FillRectangle(new RectangleF(sx + 2f, sy + SlotSize - 2f - maskH, SlotSize - 4f, maskH), new ColorRgba(12, 16, 26, 185));
            }
            else if (gcdRem > 0.02f)
            {
                batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), new ColorRgba(8, 10, 16, 125));
                float frac = Math.Clamp(gcdRem / gcdDur, 0f, 1f);
                float maskH = (SlotSize - 4f) * frac;
                batch.FillRectangle(new RectangleF(sx + 2f, sy + SlotSize - 2f - maskH, SlotSize - 4f, maskH), new ColorRgba(56, 189, 248, 55));
            }
            else if (!hasResources)
            {
                batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), new ColorRgba(10, 12, 22, 130));
            }
        }

        if (hoveredDef is not null)
        {
            const float tipW = 248f;
            const float tipH = 56f;
            float tipX = Math.Clamp(hoveredX + (SlotSize * 0.5f) - (tipW * 0.5f), HudLayout.EdgeMargin, viewportWidth - tipW - HudLayout.EdgeMargin);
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
        GameFontSet fonts,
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

        int visibleCount = this.LoadVisibleSlots(world);
        if (visibleCount == 0)
        {
            return;
        }

        BitmapFont numericFont = fonts.Numeric;
        BitmapFont arcaneFont = fonts.Arcane;
        BitmapFont uiFont = fonts.Ui;
        RectangleF frame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleCount);
        ColorRgba black = CarbonUiPalette.TextOutline;
        SkillDefinition? hoveredDef = null;
        float hoveredX = frame.X;
        Span<char> labelBuf = stackalloc char[16];

        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            float sx = rect.X;
            float sy = rect.Y;
            int origSlot = _visibleSlotIndices[i];
            ushort skillId = _visibleSkillIds[i];
            SkillDefinition skill = SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? found) ? found : null!;

            string? keyLabel = this.KeyLabels is not null && origSlot < this.KeyLabels.Length && !string.IsNullOrWhiteSpace(this.KeyLabels[origSlot])
                ? this.KeyLabels[origSlot]
                : null;
            if (!string.IsNullOrEmpty(keyLabel))
            {
                spriteBatch.DrawOutlinedString(
                    numericFont,
                    keyLabel,
                    new Vector2(sx + 3f, sy + 2f),
                    CarbonUiPalette.TextWarm,
                    black,
                    1,
                    0.72f);
            }

            if (skillId == hoveredSkillId)
            {
                hoveredDef = skill;
                hoveredX = sx;
            }

            byte rank = world.GetSkillRank(skillId);
            SkillSpec spec = skill.EvaluateRank(rank);
            float cd = world.GetSkillCooldown(skillId);
            if (cd > 0.05f)
            {
                ReadOnlySpan<char> cdSpan = FormatCooldownSpan(cd, labelBuf);
                CarbonUiSkin.DrawCenteredText(spriteBatch, numericFont, cdSpan, in rect, CarbonUiPalette.TextPrimary, black, 0.92f);
            }
            else
            {
                ReadOnlySpan<char> mpSpan = FormatManaCostSpan(in spec, labelBuf);
                float mpW = numericFont.MeasureString(mpSpan, scale: 0.68f).Width;
                spriteBatch.DrawOutlinedString(
                    numericFont,
                    mpSpan,
                    new Vector2(sx + SlotSize - mpW - 2.5f, sy + SlotSize - 15f),
                    new ColorRgba(125, 211, 252, 235),
                    black,
                    1,
                    0.68f);
            }
        }

        if (hoveredDef is not null)
        {
            byte rank = world.GetSkillRank(hoveredDef.Id);
            byte effectiveRank = rank > 0 ? rank : (byte)1;
            SkillSpec hoveredSpec = hoveredDef.EvaluateRank(effectiveRank);
            const float tipW = 248f;
            const float tipH = 56f;
            float tipX = Math.Clamp(hoveredX + (SlotSize * 0.5f) - (tipW * 0.5f), HudLayout.EdgeMargin, viewportWidth - tipW - HudLayout.EdgeMargin);
            float tipY = MathF.Max(12f, frame.Y - tipH - 8f);

            string skillName = _skillNames.Text(hoveredDef.Code, hoveredDef.DisplayName);
            string title = CarbonUiSkin.TruncateToWidth(
                arcaneFont,
                _tooltipTitle.Format("hud.skills.bar_title", new TextArg("name", skillName), new TextArg("rank", rank)),
                tipW - 18f,
                1f);
            spriteBatch.DrawOutlinedString(arcaneFont, title, new Vector2(tipX + 9f, tipY + 8f), CarbonUiPalette.TextWarm, black, 1, 1f);
            int mpPct = (int)MathF.Round(hoveredSpec.ManaCostPercent * 100f);
            int staPct = (int)MathF.Round(hoveredSpec.StaminaCostPercent * 100f);
            string costLine = _tooltipDetail.Format(
                "hud.skills.cost_pct",
                new TextArg("mp", mpPct),
                new TextArg("sta", staPct),
                new TextArg("cd", hoveredSpec.CooldownSeconds, decimals: 1));
            spriteBatch.DrawOutlinedString(uiFont, CarbonUiSkin.TruncateToWidth(uiFont, costLine, tipW - 18f, 1f), new Vector2(tipX + 9f, tipY + 30f), CarbonUiPalette.TextMuted, black, 1, 1f);
        }
    }

    internal static void DrawSkillGlyph(GeometryBatch batch, SkillAnimArchetype anim, Vector2 center, ColorRgba accent, bool ready, byte tier = 1, float scale = 1f)
    {
        byte alpha = ready ? (byte)245 : (byte)135;
        ColorRgba col = accent.WithAlpha(alpha);
        ColorRgba core = tier >= 3
            ? new ColorRgba(254, 240, 138, alpha)
            : new ColorRgba(248, 250, 252, ready ? (byte)220 : (byte)110);

        switch (anim)
        {
            case SkillAnimArchetype.SpinSlash:
                batch.DrawCircle(center, 11.5f * scale, col, 16, 2.3f * scale);
                batch.DrawCircle(center, 6.2f * scale, core, 12, 1.5f * scale);
                batch.DrawLine(center - (new Vector2(10.5f, -5.5f) * scale), center + (new Vector2(10.5f, 5.5f) * scale), core, 2.0f * scale);
                break;

            case SkillAnimArchetype.ArcaneWave:
                Vector2 tTop = center + (new Vector2(0f, -12.5f) * scale);
                Vector2 tRight = center + (new Vector2(11.5f, 9f) * scale);
                Vector2 tLeft = center + (new Vector2(-11.5f, 9f) * scale);
                batch.FillTriangle(tTop, tRight, tLeft, col.WithAlpha((byte)(alpha * 0.65f)));
                batch.DrawLine(tTop, tRight, core, 1.8f * scale);
                batch.DrawLine(tRight, tLeft, core, 1.8f * scale);
                batch.DrawLine(tLeft, tTop, core, 1.8f * scale);
                batch.FillCircle(center + (new Vector2(0f, 1f) * scale), 3.4f * scale, core, 10);
                break;

            case SkillAnimArchetype.EarthSlam:
                batch.FillRectangle(new RectangleF(center.X - (11f * scale), center.Y + (4f * scale), 22f * scale, 5f * scale), col);
                batch.DrawLine(center + (new Vector2(-8f, -10f) * scale), center + (new Vector2(0f, 4f) * scale), core, 2.3f * scale);
                batch.DrawLine(center + (new Vector2(8f, -10f) * scale), center + (new Vector2(0f, 4f) * scale), core, 2.3f * scale);
                batch.DrawCircle(center + (new Vector2(0f, 4f) * scale), 9f * scale, col.WithAlpha((byte)(alpha * 0.7f)), 12, 1.4f * scale);
                break;

            case SkillAnimArchetype.ShadowDash:
                batch.FillTriangle(center + (new Vector2(-12f, 7f) * scale), center + (new Vector2(12f, -9f) * scale), center + (new Vector2(3f, 8f) * scale), col);
                batch.DrawLine(center + (new Vector2(-12f, 0f) * scale), center + (new Vector2(6f, -10f) * scale), core, 2.0f * scale);
                batch.DrawLine(center + (new Vector2(-8f, 9f) * scale), center + (new Vector2(10f, -2f) * scale), core, 1.6f * scale);
                break;

            case SkillAnimArchetype.VolleyShot:
                for (int b = -1; b <= 1; b++)
                {
                    float ang = b * 0.34f;
                    Vector2 dir = new(MathF.Cos(ang - 0.6f), MathF.Sin(ang - 0.6f));
                    batch.DrawLine(center - (dir * (9f * scale)), center + (dir * (10f * scale)), b == 0 ? core : col, 1.9f * scale);
                }
                break;

            case SkillAnimArchetype.FlameBurst:
                batch.FillCircle(center + (new Vector2(0f, 2f) * scale), 8.5f * scale, col.WithAlpha((byte)(alpha * 0.8f)), 14);
                batch.FillTriangle(center + (new Vector2(-7f, 2f) * scale), center + (new Vector2(0f, -13f) * scale), center + (new Vector2(7f, 2f) * scale), col);
                batch.FillCircle(center + (new Vector2(0f, 2f) * scale), 4f * scale, core, 10);
                break;

            case SkillAnimArchetype.LightningStrike:
                batch.DrawLine(center + (new Vector2(3f, -13f) * scale), center + (new Vector2(-5f, -1f) * scale), col, 2.6f * scale);
                batch.DrawLine(center + (new Vector2(-5f, -1f) * scale), center + (new Vector2(5f, 1f) * scale), core, 2.4f * scale);
                batch.DrawLine(center + (new Vector2(5f, 1f) * scale), center + (new Vector2(-3f, 13f) * scale), col, 2.6f * scale);
                break;

            case SkillAnimArchetype.GuardAegis:
                batch.FillCircle(center, 9.5f * scale, col.WithAlpha((byte)(alpha * 0.45f)), 14);
                batch.DrawCircle(center, 10.5f * scale, core, 16, 2.0f * scale);
                batch.FillRectangle(new RectangleF(center.X - (2.2f * scale), center.Y - (6.5f * scale), 4.4f * scale, 13f * scale), core);
                batch.FillRectangle(new RectangleF(center.X - (6.5f * scale), center.Y - (2.2f * scale), 13f * scale, 4.4f * scale), core);
                break;

            case SkillAnimArchetype.UnarmedFist:
                batch.FillCircle(center + (new Vector2(0f, -1f) * scale), 7.5f * scale, col.WithAlpha((byte)(alpha * 0.8f)), 12);
                batch.DrawCircle(center + (new Vector2(0f, -1f) * scale), 8.2f * scale, core, 12, 1.8f * scale);
                batch.FillRectangle(new RectangleF(center.X - (5f * scale), center.Y + (4f * scale), 10f * scale, 4.2f * scale), core);
                break;

            case SkillAnimArchetype.BladeEdge:
                batch.DrawLine(center + (new Vector2(-9f, 9f) * scale), center + (new Vector2(10f, -10f) * scale), core, 2.8f * scale);
                batch.DrawLine(center + (new Vector2(-9f, 2f) * scale), center + (new Vector2(-2f, 9f) * scale), col, 2.2f * scale);
                break;

            case SkillAnimArchetype.StaffFocus:
                batch.DrawLine(center + (new Vector2(-6f, 11f) * scale), center + (new Vector2(4f, -4f) * scale), col, 2.2f * scale);
                batch.FillCircle(center + (new Vector2(5.5f, -6.5f) * scale), 4.5f * scale, core, 12);
                batch.DrawCircle(center + (new Vector2(5.5f, -6.5f) * scale), 7f * scale, col, 12, 1.4f * scale);
                break;

            case SkillAnimArchetype.BowString:
                batch.DrawLine(center + (new Vector2(-5f, -11f) * scale), center + (new Vector2(-5f, 11f) * scale), col, 1.5f * scale);
                batch.DrawLine(center + (new Vector2(-5f, -11f) * scale), center + (new Vector2(4f, 0f) * scale), core, 2.2f * scale);
                batch.DrawLine(center + (new Vector2(4f, 0f) * scale), center + (new Vector2(-5f, 11f) * scale), core, 2.2f * scale);
                batch.DrawLine(center + (new Vector2(-7f, 0f) * scale), center + (new Vector2(10f, 0f) * scale), core, 1.8f * scale);
                break;

            case SkillAnimArchetype.AxeCleaver:
                batch.DrawLine(center + (new Vector2(-6f, 11f) * scale), center + (new Vector2(5f, -8f) * scale), col, 2.2f * scale);
                batch.FillTriangle(center + (new Vector2(1f, -9f) * scale), center + (new Vector2(10f, -5f) * scale), center + (new Vector2(3f, 2f) * scale), core);
                break;

            case SkillAnimArchetype.PickaxeStrike:
                batch.DrawLine(center + (new Vector2(-5f, 11f) * scale), center + (new Vector2(3f, -6f) * scale), col, 2.2f * scale);
                batch.DrawLine(center + (new Vector2(-6f, -8f) * scale), center + (new Vector2(9f, -4f) * scale), core, 2.6f * scale);
                break;

            case SkillAnimArchetype.SelfAura:
            default:
                batch.DrawCircle(center, 10.5f * scale, col, 14, 1.8f * scale);
                batch.FillRectangle(new RectangleF(center.X - (2.2f * scale), center.Y - (7.5f * scale), 4.4f * scale, 15f * scale), core);
                batch.FillRectangle(new RectangleF(center.X - (7.5f * scale), center.Y - (2.2f * scale), 15f * scale, 4.4f * scale), core);
                break;
        }
    }

    internal static int CountVisibleSlots(IWorldCombatView world, Span<ushort> buffer)
    {
        world.CopyEquippedSkillSlots(buffer);
        int count = 0;
        for (int i = 0; i < buffer.Length && i < SlotCount; i++)
        {
            ushort skillId = buffer[i];
            if (skillId != 0 &&
                SkillCatalog.Skills.TryGet(skillId, out _) &&
                world.GetSkillRank(skillId) > 0)
            {
                count++;
            }
        }

        return count;
    }

    internal static ColorRgba ResolveAccentColor(SkillDefinition skill) =>
        CarbonUiSkin.ParseHexColor(skill.AccentHex, CarbonUiPalette.BorderActive);

    private static ReadOnlySpan<char> FormatCooldownSpan(float cd, Span<char> buffer)
    {
        if (cd >= 10f)
        {
            int secs = (int)MathF.Ceiling(cd);
            return secs.TryFormat(buffer, out int n, provider: CultureInfo.InvariantCulture) ? buffer[..n] : [];
        }

        if (cd.TryFormat(buffer, out int len, "F1", CultureInfo.InvariantCulture) && len < buffer.Length)
        {
            buffer[len] = 's';
            return buffer[..(len + 1)];
        }

        return [];
    }

    private static ReadOnlySpan<char> FormatManaCostSpan(in SkillSpec spec, Span<char> buffer)
    {
        int mpPct = (int)MathF.Round(spec.ManaCostPercent * 100f);
        if (mpPct > 0)
        {
            if (mpPct.TryFormat(buffer, out int n, provider: CultureInfo.InvariantCulture) && n < buffer.Length)
            {
                buffer[n] = '%';
                return buffer[..(n + 1)];
            }

            return [];
        }

        int flat = (int)spec.ManaCost;
        return flat.TryFormat(buffer, out int m, provider: CultureInfo.InvariantCulture) ? buffer[..m] : [];
    }

    private static ColorRgba ResolveTierBorder(byte tier) => tier switch
    {
        >= 3 => new ColorRgba(250, 204, 21, 255),
        2 => new ColorRgba(168, 85, 247, 255),
        _ => CarbonUiPalette.BorderActive,
    };

    private int LoadVisibleSlots(IWorldCombatView world)
    {
        world.CopyEquippedSkillSlots(_slots);
        int count = 0;
        for (int i = 0; i < SlotCount; i++)
        {
            ushort skillId = _slots[i];
            if (skillId != 0 &&
                SkillCatalog.Skills.TryGet(skillId, out _) &&
                world.GetSkillRank(skillId) > 0)
            {
                _visibleSlotIndices[count] = i;
                _visibleSkillIds[count] = skillId;
                count++;
            }
        }

        return count;
    }
}
