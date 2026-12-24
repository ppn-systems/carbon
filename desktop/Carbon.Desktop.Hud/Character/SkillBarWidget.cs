// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Data.Registry;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.Common;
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
    private const int SlotCount = HudBarLayout.SkillBarSlotCount;
    private const float SlotSize = HudBarLayout.SkillBarSlotSize;

    /// <summary>The icons are drawn for a 34 unit slot.</summary>
    private const float GlyphScale = SlotSize / 34f;

    private const byte TintAlpha = 56;
    private const float LabelClearance = 5f;

    private static readonly ColorRgba s_slotFill = new(255, 255, 255, 20);
    private static readonly ColorRgba s_pressRing = new(224, 202, 152);

    private readonly SkillTooltipBuilder _tooltip = new();
    private readonly ushort[] _slots = new ushort[SlotCount];
    private readonly int[] _visibleSlotIndices = new int[SlotCount];
    private readonly SlotReactions _reactions;
    private bool _reduceMotion;
    private bool _rings = true;

    public SkillBarWidget(SlotReactions? reactions = null) => _reactions = reactions ?? new SlotReactions();
    private readonly ushort[] _visibleSkillIds = new ushort[SlotCount];

    /// <summary>Gets or sets whether the bar shows <see cref="SkillBarPreview"/> in place of the player's skills.</summary>
    internal bool ShowPreview { get; set; }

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

        RectangleF frame = HudBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleCount);
        if (!frame.Contains(mousePos))
        {
            return false;
        }

        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudBarLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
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
        float animTime = 0f,
        bool reduceMotion = false,
        bool hideBar = false)
    {
        _reactions.Step(animTime);
        _reduceMotion = reduceMotion;
        if (hideBar)
        {
            return;
        }

        int visibleCount = this.LoadVisibleSlots(world);
        if (visibleCount == 0)
        {
            return;
        }

        RectangleF frame = HudBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleCount);
        HudPlate.Draw(spriteBatch, skin, in frame);
        for (int i = 0; i < visibleCount; i++)
        {
            int slot = _visibleSlotIndices[i];
            _reactions.ObserveSkill(slot, _visibleSkillIds[i], this.CooldownOf(world, _visibleSkillIds[i]));
            RectangleF rect = this.PoppedRect(in frame, i, slot, viewportWidth);
            skin.DrawFill(spriteBatch, in rect, s_slotFill);
            if (ResolveSkills(world).TryGet(_visibleSkillIds[i], out SkillDefinition? skill))
            {
                // A wash of the skill's colour, so the slots are told apart and the veil has something to darken.
                skin.DrawFill(spriteBatch, in rect, SkillGlyphRenderer.ResolveAccentColor(skill) with { A = TintAlpha });
            }
        }
    }

    public ushort DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool hideBar = false,
        bool rings = true)
    {
        _rings = rings;
        if (hideBar)
        {
            return 0;
        }

        int visibleCount = this.LoadVisibleSlots(world);
        if (visibleCount == 0)
        {
            return 0;
        }

        RectangleF frame = HudBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleCount);
        DefinitionRegistry<ushort, SkillDefinition> skills = ResolveSkills(world);
        SkillDefinition? hoveredDef = null;
        float hoveredX = frame.X;

        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudBarLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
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

            byte rank = this.RankOf(world, skillId);
            ColorRgba accent = SkillGlyphRenderer.ResolveAccentColor(skill);
            SkillSpec spec = skill.EvaluateRank(rank);
            float cd = this.CooldownOf(world, skillId);
            float gcdRem = world.SkillActionLockRemaining;
            float gcdDur = MathF.Max(0.1f, world.SkillActionLockDuration);
            bool ready = spec.IsReady(cd, gcdRem, world.LocalPlayerMana, world.LocalPlayerMaxMana, world.LocalPlayerStamina, world.LocalPlayerMaxStamina);

            int slot = _visibleSlotIndices[i];
            // Pixel icons keep whole cells (docs/art/hud-ui.md), so a press sinks one by a unit instead of shrinking it.
            Vector2 sink = _reactions.IconScale(SlotReactions.Skill(slot), _reduceMotion) < 1f ? Vector2.UnitY : Vector2.Zero;
            SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, IconCenter(in rect) + sink, accent, ready || cd > 0.02f, spec.VisualTier, GlyphScale);

            // Compact rank pips tucked bottom-left below icon, leaving bottom-right clear for mana cost %.
            for (int r = 0; r < rank && r < skill.MaxRank; r++)
            {
                ColorRgba pipColor = spec.VisualTier >= 3
                    ? new ColorRgba(250, 204, 21, 255)
                    : (spec.VisualTier == 2 ? new ColorRgba(96, 165, 250, 255) : UiPalette.BorderActive);
                batch.FillRectangle(new RectangleF(sx + 3.5f + (r * 3.5f), sy + SlotSize - 5f, 2.5f, 2f), pipColor);
            }

            // The clockwise veil of this skill's wait, else of the cast lock every skill shares.
            RectangleF veil = new(sx + 1f, sy + 1f, SlotSize - 2f, SlotSize - 2f);
            if (cd > 0.02f && spec.CooldownSeconds > 0.1f)
            {
                CooldownSweep.Draw(batch, in veil, cd / spec.CooldownSeconds, UiPalette.CooldownVeil, UiPalette.CooldownHand);
            }
            else if (gcdRem > 0.02f)
            {
                batch.FillRectangle(in veil, UiPalette.UnreadyDim);
                CooldownSweep.Draw(batch, in veil, gcdRem / gcdDur, UiPalette.CastLockVeil);
            }
            else if (!ready)
            {
                batch.FillRectangle(in veil, UiPalette.UnreadyDim);
            }

            if (_rings)
            {
                this.DrawRings(batch, in rect, slot, accent);
            }
        }

        if (hoveredDef is not null)
        {
            this.UpdateTooltip(world, hoveredDef);
            RectangleF anchor = TooltipAnchor(in frame, hoveredX);
            _tooltip.DrawPanel(batch, in anchor, default, viewportWidth, viewportHeight, keepClear: frame, minX: frame.X);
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

        _tooltip.Fonts = fonts; // the panel is measured with them in the next geometry pass
        BitmapFont numericFont = fonts.Numeric;
        RectangleF frame = HudBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleCount);
        DefinitionRegistry<ushort, SkillDefinition> skills = ResolveSkills(world);
        ColorRgba black = UiPalette.TextOutline;
        SkillDefinition? hoveredDef = null;
        float hoveredX = frame.X;
        Span<char> labelBuf = stackalloc char[16];

        // Pass 1 (Numeric): draw slot keybinds and cooldown overlays; Pass 2 (NumericCaption): draw mana costs.
        for (int i = 0; i < visibleCount; i++)
        {
            RectangleF rect = HudBarLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            float sx = rect.X;
            float sy = rect.Y;
            int origSlot = _visibleSlotIndices[i];
            ushort skillId = _visibleSkillIds[i];
            if (!skills.TryGet(skillId, out SkillDefinition? skill))
            {
                continue;
            }

            string keyLabel = GameText.CompactKeyName(GameAction.Skill1 + origSlot);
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

            float cd = this.CooldownOf(world, skillId);
            if (cd > 0.05f)
            {
                ReadOnlySpan<char> cdSpan = FormatCooldownSpan(cd, labelBuf);
                RectangleF below = new(rect.X, rect.Y + LabelClearance, rect.Width, rect.Height); // clear of the key label
                NineSliceUiSkin.DrawCenteredText(spriteBatch, numericFont, cdSpan, in below, UiPalette.TextPrimary, black, 0.92f);
            }
        }

        BitmapFont captionFont = fonts.NumericCaption;
        for (int i = 0; i < visibleCount; i++)
        {
            ushort skillId = _visibleSkillIds[i];
            if (!skills.TryGet(skillId, out SkillDefinition? skill) || this.CooldownOf(world, skillId) > 0.05f)
            {
                continue;
            }

            RectangleF rect = HudBarLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            byte rank = this.RankOf(world, skillId);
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
            this.UpdateTooltip(world, hoveredDef);
            RectangleF anchor = TooltipAnchor(in frame, hoveredX);
            _tooltip.DrawLines(spriteBatch, fonts, in anchor, default, viewportWidth, viewportHeight, keepClear: frame, minX: frame.X);
        }
    }

    // A ready skill swells back to size, its slot with it.
    private RectangleF PoppedRect(in RectangleF frame, int index, int slot, int viewportWidth)
    {
        RectangleF rect = HudBarLayout.GetSkillBarSlotRect(in frame, index, viewportWidth);
        float grow = rect.Width * (_reactions.ReadyPop(slot, _reduceMotion) - 1f) * 0.5f;
        return new RectangleF(rect.X - grow, rect.Y - grow, rect.Width + (grow * 2f), rect.Height + (grow * 2f));
    }

    private void DrawRings(GeometryBatch batch, in RectangleF rect, int slot, ColorRgba accent)
    {
        if (_reactions.TryReadyRing(slot, out float ready))
        {
            batch.DrawRectangle(rect, accent with { A = (byte)(255f * ready) }, 2f);
        }

        if (_reactions.TryPressRing(SlotReactions.Skill(slot), _reduceMotion, out float grow, out float alpha))
        {
            batch.DrawRectangle(new RectangleF(rect.X - grow, rect.Y - grow, rect.Width + (grow * 2f), rect.Height + (grow * 2f)), s_pressRing with { A = (byte)(255f * alpha) }, 2f);
        }
    }

    /// <summary>Where the icon of the skill in <paramref name="slot"/> is centred.</summary>
    internal static Vector2 IconCenter(in RectangleF slot) => new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));

    // The hovered slot's column over the whole bar, so the tooltip goes above the bar and covers no other slot.
    private static RectangleF TooltipAnchor(in RectangleF frame, float slotX) => new(slotX, frame.Y, SlotSize, frame.Height);

    private void UpdateTooltip(IWorldCombatView world, SkillDefinition skill) =>
        _ = _tooltip.Update(skill, world.GetSkillRank(skill.Id), world.LocalPlayerMaxMana, world.LocalPlayerMaxStamina, world.Progression?.Current);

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

    private byte RankOf(IWorldCombatView world, ushort skillId) => this.ShowPreview ? SkillBarPreview.Rank : world.GetSkillRank(skillId);

    private float CooldownOf(IWorldCombatView world, ushort skillId)
    {
        if (!this.ShowPreview)
        {
            return world.GetSkillCooldown(skillId);
        }

        return ResolveSkills(world).TryGet(skillId, out SkillDefinition? skill)
            ? SkillBarPreview.ShareOf(skillId - 1) * skill.EvaluateRank(SkillBarPreview.Rank).CooldownSeconds
            : 0f;
    }

    private int LoadVisibleSlots(IWorldCombatView world)
    {
        if (this.ShowPreview)
        {
            for (int i = 0; i < SkillBarPreview.Count; i++)
            {
                _visibleSlotIndices[i] = i;
                _visibleSkillIds[i] = (ushort)(i + 1);
            }

            return SkillBarPreview.Count;
        }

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
