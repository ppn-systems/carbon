// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Data.Registry;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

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
        NineSliceUiSkin skin,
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
        skin.DrawCard(spriteBatch, in frame, UiPalette.BorderOuter, bodyAlpha: 236);
        DefinitionRegistry<ushort, SkillDefinition> skills = ResolveSkills(world);

        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            ushort skillId = _visibleSkillIds[i];
            if (!skills.TryGet(skillId, out SkillDefinition? skill))
            {
                continue;
            }

            byte rank = world.GetSkillRank(skillId);
            SkillSpec spec = skill.EvaluateRank(rank);
            float cd = world.GetSkillCooldown(skillId);
            bool ready = spec.IsReady(cd, world.SkillActionLockRemaining, world.LocalPlayerMana, world.LocalPlayerMaxMana, world.LocalPlayerStamina, world.LocalPlayerMaxStamina);
            ColorRgba border = !ready
                ? UiPalette.BorderSubtle
                : ResolveTierBorder(spec.VisualTier);
            skin.DrawSlot(spriteBatch, in rect, UiPalette.CardFill, border);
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
        DefinitionRegistry<ushort, SkillDefinition> skills = ResolveSkills(world);
        SkillDefinition? hoveredDef = null;
        float hoveredX = frame.X;

        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            float sx = rect.X;
            float sy = rect.Y;
            ushort skillId = _visibleSkillIds[i];
            if (!skills.TryGet(skillId, out SkillDefinition? skill))
            {
                continue;
            }

            if (mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value))
            {
                hoveredDef = skill;
                hoveredX = sx;
            }

            byte rank = world.GetSkillRank(skillId);
            ColorRgba accent = SkillGlyphRenderer.ResolveAccentColor(skill);
            SkillSpec spec = skill.EvaluateRank(rank);
            float cd = world.GetSkillCooldown(skillId);
            float gcdRem = world.SkillActionLockRemaining;
            float gcdDur = MathF.Max(0.1f, world.SkillActionLockDuration);
            bool ready = spec.IsReady(cd, gcdRem, world.LocalPlayerMana, world.LocalPlayerMaxMana, world.LocalPlayerStamina, world.LocalPlayerMaxStamina);

            SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, new Vector2(sx + (SlotSize * 0.5f), sy + (SlotSize * 0.44f)), accent, ready, spec.VisualTier);

            // Compact rank pips tucked bottom-left below icon, leaving bottom-right clear for mana cost %.
            for (int r = 0; r < rank && r < skill.MaxRank; r++)
            {
                ColorRgba pipColor = spec.VisualTier >= 3
                    ? new ColorRgba(250, 204, 21, 255)
                    : (spec.VisualTier == 2 ? new ColorRgba(96, 165, 250, 255) : UiPalette.BorderActive);
                batch.FillRectangle(new RectangleF(sx + 3.5f + (r * 3.5f), sy + SlotSize - 5f, 2.5f, 2f), pipColor);
            }

            // Cooldown dim overlay + rising progress veil (or shared cast-lock GCD sweep across other skills)
            if (cd > 0.02f && spec.CooldownSeconds > 0.1f)
            {
                batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), UiPalette.CooldownDim);
                float frac = Math.Clamp(cd / spec.CooldownSeconds, 0f, 1f);
                float maskH = (SlotSize - 4f) * frac;
                batch.FillRectangle(new RectangleF(sx + 2f, sy + SlotSize - 2f - maskH, SlotSize - 4f, maskH), UiPalette.CooldownVeil);
            }
            else if (gcdRem > 0.02f)
            {
                batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), UiPalette.UnreadyDim);
                float frac = Math.Clamp(gcdRem / gcdDur, 0f, 1f);
                float maskH = (SlotSize - 4f) * frac;
                batch.FillRectangle(new RectangleF(sx + 2f, sy + SlotSize - 2f - maskH, SlotSize - 4f, maskH), UiPalette.CastLockVeil);
            }
            else if (!ready)
            {
                batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), UiPalette.UnreadyDim);
            }
        }

        if (hoveredDef is not null)
        {
            const float tipW = 248f;
            const float tipH = 56f;
            float tipX = Math.Clamp(hoveredX + (SlotSize * 0.5f) - (tipW * 0.5f), HudLayout.EdgeMargin, viewportWidth - tipW - HudLayout.EdgeMargin);
            float tipY = MathF.Max(12f, frame.Y - tipH - 8f);
            RectangleF tipBox = new(tipX, tipY, tipW, tipH);
            batch.FillRectangle(tipBox, UiPalette.WindowFill);
            batch.DrawRectangle(tipBox, UiPalette.BorderOuter, 1.4f);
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
        DefinitionRegistry<ushort, SkillDefinition> skills = ResolveSkills(world);
        ColorRgba black = UiPalette.TextOutline;
        SkillDefinition? hoveredDef = null;
        float hoveredX = frame.X;
        Span<char> labelBuf = stackalloc char[16];

        // Pass 1 (Numeric): draw slot keybinds and cooldown overlays; Pass 2 (NumericCaption): draw mana costs.
        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            float sx = rect.X;
            float sy = rect.Y;
            int origSlot = _visibleSlotIndices[i];
            ushort skillId = _visibleSkillIds[i];
            if (!skills.TryGet(skillId, out SkillDefinition? skill))
            {
                continue;
            }

            string? keyLabel = this.KeyLabels is not null && origSlot < this.KeyLabels.Length && !string.IsNullOrWhiteSpace(this.KeyLabels[origSlot])
                ? this.KeyLabels[origSlot]
                : null;
            if (!string.IsNullOrEmpty(keyLabel))
            {
                spriteBatch.DrawOutlinedString(
                    numericFont,
                    keyLabel,
                    new Vector2(sx + 3f, sy + 2f),
                    UiPalette.TextWarm,
                    black,
                    1,
                    0.72f);
            }

            if (skillId == hoveredSkillId)
            {
                hoveredDef = skill;
                hoveredX = sx;
            }

            float cd = world.GetSkillCooldown(skillId);
            if (cd > 0.05f)
            {
                ReadOnlySpan<char> cdSpan = FormatCooldownSpan(cd, labelBuf);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, numericFont, cdSpan, in rect, UiPalette.TextPrimary, black, 0.92f);
            }
        }

        BitmapFont captionFont = fonts.NumericCaption;
        for (int i = 0; i < visibleCount; i++)
        {
            ushort skillId = _visibleSkillIds[i];
            if (!skills.TryGet(skillId, out SkillDefinition? skill) || world.GetSkillCooldown(skillId) > 0.05f)
            {
                continue;
            }

            RectangleF rect = HudLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            byte rank = world.GetSkillRank(skillId);
            SkillSpec spec = skill.EvaluateRank(rank);
            ReadOnlySpan<char> mpSpan = FormatManaCostSpan(in spec, labelBuf);
            float mpW = captionFont.MeasureString(mpSpan, scale: 1f).Width;
            spriteBatch.DrawOutlinedString(
                captionFont,
                mpSpan,
                new Vector2(rect.X + SlotSize - mpW - 2.5f, rect.Y + SlotSize - 15f),
                UiPalette.ManaText,
                black,
                1,
                1f);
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
            string title = NineSliceUiSkin.TruncateToWidth(
                arcaneFont,
                _tooltipTitle.Format("hud.skills.bar_title", new TextArg("name", skillName), new TextArg("rank", rank)),
                tipW - 18f,
                1f);
            spriteBatch.DrawOutlinedString(arcaneFont, title, new Vector2(tipX + 9f, tipY + 8f), UiPalette.TextWarm, black, 1, 1f);
            int mpPct = (int)MathF.Round(hoveredSpec.ManaCostPercent * 100f);
            int staPct = (int)MathF.Round(hoveredSpec.StaminaCostPercent * 100f);
            string costLine = _tooltipDetail.Format(
                "hud.skills.cost_pct",
                new TextArg("mp", mpPct),
                new TextArg("sta", staPct),
                new TextArg("cd", hoveredSpec.CooldownSeconds, decimals: 1));
            spriteBatch.DrawOutlinedString(uiFont, NineSliceUiSkin.TruncateToWidth(uiFont, costLine, tipW - 18f, 1f), new Vector2(tipX + 9f, tipY + 30f), UiPalette.TextMuted, black, 1, 1f);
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
                ResolveSkills(world).TryGet(skillId, out _) &&
                world.GetSkillRank(skillId) > 0)
            {
                count++;
            }
        }

        return count;
    }

    private static DefinitionRegistry<ushort, SkillDefinition> ResolveSkills(IWorldCombatView world) =>
        world.Skills?.Current ?? SkillBookCatalog.Embedded;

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
        _ => UiPalette.BorderActive,
    };

    private int LoadVisibleSlots(IWorldCombatView world)
    {
        world.CopyEquippedSkillSlots(_slots);
        int count = 0;
        for (int i = 0; i < SlotCount; i++)
        {
            ushort skillId = _slots[i];
            if (skillId != 0 &&
                ResolveSkills(world).TryGet(skillId, out _) &&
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
