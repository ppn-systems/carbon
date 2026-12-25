// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The skill tooltip of the skill window and the skill bar, in the item tooltip's look, order and spacing
/// (<see cref="UiLineCard"/>): name, kind and rank, what it does, what it costs, the next rank, then the summary.
/// Lines are cached until the hovered skill, its rank or what its costs depend on changes, so hovering does not allocate
/// every frame.
/// </summary>
internal sealed class SkillTooltipBuilder
{
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly DerivedTextCache _statusNames = new("status_effects.", ".name");
    private readonly List<UiTextLine> _lines = new(8);
    private (SkillDefinition? Skill, byte Rank, float MaxMana, float MaxStamina, ProgressionConfig? Progression, int Language) _key;

    /// <summary>
    /// The fonts of the last text pass. The panel is drawn in the geometry pass, which is not given them, and needs them
    /// to measure the lines.
    /// </summary>
    public GameFontSet? Fonts { get; set; }

    /// <summary>Gets the lines of the last built tooltip.</summary>
    internal IReadOnlyList<UiTextLine> Lines => _lines;

    /// <summary>Rebuilds the lines when the skill, its rank, the pools, the training table or the language changed.</summary>
    /// <returns><see langword="true"/> when the lines were rebuilt.</returns>
    public bool Update(SkillDefinition skill, byte rank, float maxMana, float maxStamina, ProgressionConfig? progression)
    {
        (SkillDefinition?, byte, float, float, ProgressionConfig?, int) key = (skill, rank, maxMana, maxStamina, progression, GameText.Current.Version);
        if (_key.Equals(key) && _lines.Count > 0)
        {
            return false;
        }

        _key = key;
        this.Build(skill, rank, maxMana, maxStamina, progression);
        return true;
    }

    /// <summary>Draws the panel of the built lines beside <paramref name="anchor"/>, framed in the skill's colour.</summary>
    public void DrawPanel(
        GeometryBatch batch,
        in RectangleF anchor,
        in RectangleF window,
        int viewportWidth,
        int viewportHeight,
        float scale = 1f,
        float textScale = 1f,
        in RectangleF keepClear = default,
        float minX = 0f)
    {
        // The signature is shared with the skill windows: the card stands beside its anchor at one size, so these no longer matter.
        _ = window;
        _ = scale;
        _ = textScale;
        if (this.Fonts is not { } fonts || _key.Skill is not { } skill)
        {
            return;
        }

        RectangleF tip = this.Place(fonts, in anchor, viewportWidth, viewportHeight, in keepClear, minX);
        UiLineCard.Draw(batch, in tip, SkillGlyphRenderer.ResolveAccentColor(skill));
    }

    /// <summary>Draws the built lines where <see cref="DrawPanel"/> puts its panel.</summary>
    public void DrawLines(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        in RectangleF anchor,
        in RectangleF window,
        int viewportWidth,
        int viewportHeight,
        float scale = 1f,
        float textScale = 1f,
        in RectangleF keepClear = default,
        float minX = 0f)
    {
        // The signature is shared with the skill windows: the card stands beside its anchor at one size, so these no longer matter.
        _ = window;
        _ = scale;
        _ = textScale;
        this.Fonts = fonts;
        RectangleF tip = this.Place(fonts, in anchor, viewportWidth, viewportHeight, in keepClear, minX);
        UiLineCard.DrawText(spriteBatch, fonts, _lines, in tip);
    }

    // minX keeps the bar's tooltip right of the chat column, which is drawn after the bar and would write over it.
    private RectangleF Place(GameFontSet fonts, in RectangleF anchor, int viewportWidth, int viewportHeight, in RectangleF keepClear, float minX)
    {
        RectangleF tip = UiLineCard.Place(_lines, fonts, in anchor, viewportWidth, viewportHeight, in keepClear);
        return new RectangleF(MathF.Max(tip.X, minX), tip.Y, tip.Width, tip.Height);
    }

    /// <summary>Draws the skill window's tooltip panel for the card or bar slot under the cursor.</summary>
    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        List<SkillDefinition> allSkills,
        List<SkillDefinition> tabSkills,
        ushort[] equippedSlots,
        bool showPassives,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        if (this.TryHover(world, allSkills, tabSkills, equippedSlots, showPassives, viewportWidth, viewportHeight, mouseScreenPos, out PlayerModalLayout layout, out RectangleF anchor))
        {
            this.DrawPanel(batch, in anchor, PlayerModalTabs.WindowRect(in layout), viewportWidth, viewportHeight, layout.Scale, layout.TextScale);
        }
    }

    /// <summary>Draws the skill window's tooltip text for the card or bar slot under the cursor.</summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldReadModel world,
        List<SkillDefinition> allSkills,
        List<SkillDefinition> tabSkills,
        ushort[] equippedSlots,
        bool showPassives,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        this.Fonts = fonts;
        if (this.TryHover(world, allSkills, tabSkills, equippedSlots, showPassives, viewportWidth, viewportHeight, mouseScreenPos, out PlayerModalLayout layout, out RectangleF anchor))
        {
            this.DrawLines(spriteBatch, fonts, in anchor, PlayerModalTabs.WindowRect(in layout), viewportWidth, viewportHeight, layout.Scale, layout.TextScale);
        }
    }

    private bool TryHover(
        IWorldReadModel world,
        List<SkillDefinition> allSkills,
        List<SkillDefinition> tabSkills,
        ushort[] equippedSlots,
        bool showPassives,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        out PlayerModalLayout layout,
        out RectangleF anchor)
    {
        layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        anchor = default;
        if (mouseScreenPos is not { } mouse ||
            !TryFindHoveredSkill(in layout, mouse, allSkills, tabSkills, equippedSlots, showPassives, out SkillDefinition skill, out anchor))
        {
            return false;
        }

        _ = this.Update(skill, world.GetSkillRank(skill.Id), world.LocalPlayerMaxMana, world.LocalPlayerMaxStamina, world.Progression?.Current);
        return true;
    }

    private void Build(SkillDefinition skill, byte rank, float maxMana, float maxStamina, ProgressionConfig? progression)
    {
        SkillSpec spec = skill.EvaluateRank(rank > 0 ? rank : (byte)1);
        _lines.Clear();
        _lines.Add(new UiTextLine(_skillNames.Text(skill.Code, skill.DisplayName), rank > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary, GameFontRole.Arcane));
        _lines.Add(new UiTextLine(
            GameText.Format(
                skill.IsPassive ? "hud.skills.tip_kind_passive" : "hud.skills.tip_kind_active",
                new TextArg("rank", rank),
                new TextArg("max", skill.MaxRank)),
            UiPalette.TextMuted));

        string power;
        if (skill.IsPassive)
        {
            power = GameText.Format("hud.skills.tip_damage", new TextArg("dmg", 100 + MasteryBonusPercent(skill, rank)));
        }
        else if (spec.SelfHealRatio > 0f || spec.StaminaRestoreRatio > 0f)
        {
            power = GameText.Format(
                "hud.skills.tip_restore",
                new TextArg("hp", (int)MathF.Round(spec.SelfHealRatio * 100f)),
                new TextArg("sta", (int)MathF.Round(spec.StaminaRestoreRatio * 100f)));
        }
        else if (spec.Radius > 0f)
        {
            power = GameText.Format(
                "hud.skills.tip_damage_aoe",
                new TextArg("dmg", (int)MathF.Round(spec.DamageMultiplier * 100f)),
                new TextArg("radius", (int)MathF.Round(spec.Radius)));
        }
        else
        {
            power = GameText.Format("hud.skills.tip_damage", new TextArg("dmg", (int)MathF.Round(spec.DamageMultiplier * 100f)));
        }

        _lines.Add(new UiTextLine(power, UiPalette.TextPrimary, GameFontRole.Numeric));

        if (skill.IsPassive)
        {
            _lines.Add(new UiTextLine(GameText.Get("hud.skills.tip_passive_always"), UiPalette.TextMuted));
        }
        else
        {
            int mpPct = (int)MathF.Round(spec.ManaCostPercent * 100f);
            int staPct = (int)MathF.Round(spec.StaminaCostPercent * 100f);
            int mpFlat = (int)MathF.Ceiling(spec.ComputeManaCost(maxMana));
            string cost = staPct > 0
                ? GameText.Format(
                    "hud.skills.tip_cost_both",
                    new TextArg("mp_pct", mpPct),
                    new TextArg("mp", mpFlat),
                    new TextArg("sta_pct", staPct),
                    new TextArg("sta", (int)MathF.Ceiling(spec.ComputeStaminaCost(maxStamina))),
                    new TextArg("cd", spec.CooldownSeconds, decimals: 1))
                : GameText.Format(
                    "hud.skills.tip_cost_mp",
                    new TextArg("mp_pct", mpPct),
                    new TextArg("mp", mpFlat),
                    new TextArg("cd", spec.CooldownSeconds, decimals: 1));
            _lines.Add(new UiTextLine(cost, UiPalette.TextPrimary, GameFontRole.Numeric));
        }

        if (skill.ProcEffectKey is { Length: > 0 } procKey)
        {
            _lines.Add(new UiTextLine(
                GameText.Format(
                    "hud.skills.tip_proc",
                    new TextArg("effect", _statusNames.Text(procKey, procKey)),
                    new TextArg("chance", (int)MathF.Round(skill.ProcChanceAt(in spec) * 100f)),
                    new TextArg("level", spec.ProcLevel)),
                EnchantGlint.Violet));
        }

        _lines.Add(new UiTextLine(FormatProgress(progression, skill, rank), rank > 0 ? UiPalette.ConfirmBorder : UiPalette.TextWarm));
        _lines.Add(new UiTextLine(_skillSummaries.Text(skill.Code, skill.Summary), UiPalette.TextMuted));
    }

    /// <summary>The damage percent a mastery adds at <paramref name="rank"/>; an unlearned one previews rank 1.</summary>
    internal static int MasteryBonusPercent(SkillDefinition skill, byte rank) =>
        (int)MathF.Round((SkillMasteryPolicy.DamageMultiplier(skill, Math.Clamp(rank, (byte)1, skill.MaxRank)) - 1f) * 100f);

    private static string FormatProgress(ProgressionConfig? progression, SkillDefinition skill, byte rank)
    {
        if (rank >= skill.MaxRank)
        {
            return GameText.Get("hud.skills.tip_max_rank");
        }

        byte targetRank = (byte)(rank + 1);
        ulong reqPower = 0UL;
        ulong tnCost = 0UL;
        int durationSec = 0;
        int scrollCount = 1;
        if (progression is not null)
        {
            _ = progression.SkillTraining.TryGetScaled(targetRank, skill.TrainingTier, out reqPower, out tnCost, out durationSec, out _, out scrollCount);
        }

        SkillSpec nextSpec = skill.EvaluateRank(targetRank);
        bool isRestore = nextSpec.SelfHealRatio > 0f || nextSpec.StaminaRestoreRatio > 0f;
        int nextVal = skill.IsPassive
            ? MasteryBonusPercent(skill, targetRank)
            : (isRestore
                ? (int)MathF.Round(MathF.Max(nextSpec.SelfHealRatio, nextSpec.StaminaRestoreRatio) * 100f)
                : (int)MathF.Round(nextSpec.DamageMultiplier * 100f));
        return GameText.Format(
            skill.IsPassive ? "hud.skills.tip_next_rank_passive" : (isRestore ? "hud.skills.tip_next_rank_restore" : "hud.skills.tip_next_rank"),
            new TextArg("next", targetRank),
            new TextArg("max", skill.MaxRank),
            new TextArg("val", nextVal),
            new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(reqPower)),
            new TextArg("tn", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(tnCost)),
            new TextArg("time", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatDuration(durationSec)),
            new TextArg("scrolls", scrollCount));
    }

    private static bool TryFindHoveredSkill(
        in PlayerModalLayout layout,
        Vector2 mousePos,
        List<SkillDefinition> allSkills,
        List<SkillDefinition> tabSkills,
        ushort[] equippedSlots,
        bool showPassives,
        out SkillDefinition found,
        out RectangleF anchor)
    {
        for (int i = 0; i < tabSkills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            anchor = ClassSkillsLayout.GetCardRect(in layout, i);
            if (anchor.Contains(mousePos))
            {
                found = tabSkills[i];
                return true;
            }
        }

        if (!showPassives)
        {
            for (int b = 0; b < HudBarLayout.SkillBarSlotCount; b++)
            {
                ushort eqId = equippedSlots[b];
                anchor = ClassSkillsLayout.GetBarSlotRect(in layout, b);
                if (eqId != 0 && anchor.Contains(mousePos) && TryFindSkill(allSkills, eqId, out found))
                {
                    return true;
                }
            }
        }

        found = null!;
        anchor = default;
        return false;
    }

    internal static bool TryFindSkill(List<SkillDefinition> list, ushort skillId, out SkillDefinition found)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Id == skillId)
            {
                found = list[i];
                return true;
            }
        }

        found = null!;
        return false;
    }

    public static float DrawWrappedLine(
        SpriteBatch spriteBatch,
        BitmapFont font,
        string text,
        float x,
        float y,
        float maxWidth,
        in TextLayoutOptions wrap,
        float scale,
        ColorRgba color,
        ColorRgba outline,
        float gap)
    {
        spriteBatch.DrawOutlinedString(font, text, new Vector2(x, y), in wrap, color, outline, 1, scale);
        return y + font.MeasureString(text, maxWidth, wordWrap: true, scale).Height + gap;
    }
}
