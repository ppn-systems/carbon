// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Rendering.Hud.Character;

/// <summary>
/// Builds and renders the hover tooltip overlay for <see cref="ClassSkillsModalWidget"/>,
/// owning its own cached localized text strings (mirrors <c>ItemTooltipBuilder</c>).
/// </summary>
internal sealed class SkillTooltipBuilder
{
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly DerivedTextCache _scrollNames = new("item.", ".name");
    private readonly DerivedTextCache _statusNames = new("status_effects.", ".name");
    private readonly CachedText _tipHeader = new();
    private readonly CachedText _tipPower = new();
    private readonly CachedText _tipCost = new();
    private readonly CachedText _tipProc = new();
    private readonly CachedText _tipProgress = new();

    public void DrawGeometry(
        GeometryBatch batch,
        BitmapFont font,
        IWorldReadModel world,
        List<SkillDefinition> allSkills,
        List<SkillDefinition> tabSkills,
        ushort[] equippedSlots,
        bool showPassives,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        if (!this.TryBuild(world, font, allSkills, tabSkills, equippedSlots, showPassives, viewportWidth, viewportHeight, mouseScreenPos, out SkillDefinition skill, out _, out RectangleF tipRect, out _))
        {
            return;
        }

        ColorRgba accent = SkillGlyphRenderer.ResolveAccentColor(skill);
        float s = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight).Scale;
        batch.FillRectangle(tipRect, CarbonUiPalette.WindowFill);
        batch.FillRectangle(new RectangleF(tipRect.X, tipRect.Y, tipRect.Width, MathF.Max(2f, MathF.Round(3f * s))), accent);
        batch.DrawRectangle(tipRect, accent, 1.5f);
    }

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
        if (!this.TryBuild(
                world,
                fonts.Ui,
                allSkills,
                tabSkills,
                equippedSlots,
                showPassives,
                viewportWidth,
                viewportHeight,
                mouseScreenPos,
                out SkillDefinition skill,
                out byte rank,
                out RectangleF tipRect,
                out TooltipTextBlock text))
        {
            return;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        float tipScale = 0.82f * layout.TextScale;
        float padX = MathF.Round(10f * s);
        float padY = MathF.Round(8f * s);
        float innerW = tipRect.Width - (padX * 2f);
        float gap = MathF.Round(3f * s);
        ColorRgba black = CarbonUiPalette.TextOutline;
        TextLayoutOptions wrap = new(innerW, wordWrap: true);

        float x = tipRect.X + padX;
        float y = tipRect.Y + padY;

        y = DrawWrappedLine(spriteBatch, fonts.Arcane, text.Header, x, y, innerW, in wrap, tipScale, rank > 0 ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary, black, gap);
        y = DrawWrappedLine(spriteBatch, fonts.Ui, text.Summary, x, y, innerW, in wrap, tipScale, CarbonUiPalette.TextPrimary, black, gap);
        y = DrawWrappedLine(spriteBatch, fonts.Numeric, text.Power, x, y, innerW, in wrap, tipScale, SkillGlyphRenderer.ResolveAccentColor(skill), black, gap);
        y = DrawWrappedLine(spriteBatch, fonts.Numeric, text.Cost, x, y, innerW, in wrap, tipScale, CarbonUiPalette.TextMuted, black, gap);
        if (text.Proc is { Length: > 0 } proc)
        {
            y = DrawWrappedLine(spriteBatch, fonts.Ui, proc, x, y, innerW, in wrap, tipScale, CarbonUiPalette.TextMuted, black, gap);
        }

        _ = DrawWrappedLine(spriteBatch, fonts.Ui, text.Progress, x, y, innerW, in wrap, tipScale, rank > 0 ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.TextWarm, black, 0f);
    }

    private readonly record struct TooltipTextBlock(
        string Header,
        string Summary,
        string Power,
        string Cost,
        string? Proc,
        string Progress);

    private bool TryBuild(
        IWorldReadModel world,
        BitmapFont font,
        List<SkillDefinition> allSkills,
        List<SkillDefinition> tabSkills,
        ushort[] equippedSlots,
        bool showPassives,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        out SkillDefinition skill,
        out byte rank,
        out RectangleF tipRect,
        out TooltipTextBlock text)
    {
        if (!mouseScreenPos.HasValue)
        {
            skill = null!;
            rank = 0;
            tipRect = default;
            text = default;
            return false;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        if (!TryFindHoveredSkill(in layout, mouseScreenPos.Value, allSkills, tabSkills, equippedSlots, showPassives, out skill))
        {
            rank = 0;
            tipRect = default;
            text = default;
            return false;
        }

        rank = world.GetSkillRank(skill.Id);
        byte previewRank = rank > 0 ? rank : (byte)1;
        SkillSpec curSpec = skill.EvaluateRank(previewRank);

        string header = _tipHeader.Format(
            "hud.skills.tip_header",
            new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
            new TextArg("rank", rank),
            new TextArg("max", skill.MaxRank));

        string summary = _skillSummaries.Text(skill.Code, skill.Summary);

        string power;
        if (skill.IsPassive)
        {
            int bonusPct = (int)MathF.Round((curSpec.DamageMultiplier - 1f) * 100f);
            power = _tipPower.Format("hud.skills.tip_damage", new TextArg("dmg", 100 + bonusPct));
        }
        else if (curSpec.SelfHealRatio > 0f || curSpec.StaminaRestoreRatio > 0f)
        {
            power = _tipPower.Format(
                "hud.skills.tip_restore",
                new TextArg("hp", (int)MathF.Round(curSpec.SelfHealRatio * 100f)),
                new TextArg("sta", (int)MathF.Round(curSpec.StaminaRestoreRatio * 100f)));
        }
        else if (curSpec.Radius > 0f)
        {
            power = _tipPower.Format(
                "hud.skills.tip_damage_aoe",
                new TextArg("dmg", (int)MathF.Round(curSpec.DamageMultiplier * 100f)),
                new TextArg("radius", (int)MathF.Round(curSpec.Radius)));
        }
        else
        {
            power = _tipPower.Format(
                "hud.skills.tip_damage",
                new TextArg("dmg", (int)MathF.Round(curSpec.DamageMultiplier * 100f)));
        }

        string cost;
        if (skill.IsPassive)
        {
            cost = GameText.Get("hud.skills.tip_passive_always");
        }
        else
        {
            int mpPct = (int)MathF.Round(curSpec.ManaCostPercent * 100f);
            int staPct = (int)MathF.Round(curSpec.StaminaCostPercent * 100f);
            int mpFlat = (int)MathF.Ceiling(curSpec.ComputeManaCost(world.LocalPlayerMaxMana));
            int staFlat = (int)MathF.Ceiling(curSpec.ComputeStaminaCost(world.LocalPlayerMaxStamina));
            cost = staPct > 0
                ? _tipCost.Format(
                    "hud.skills.tip_cost_both",
                    new TextArg("mp_pct", mpPct),
                    new TextArg("mp", mpFlat),
                    new TextArg("sta_pct", staPct),
                    new TextArg("sta", staFlat),
                    new TextArg("cd", curSpec.CooldownSeconds, decimals: 1))
                : _tipCost.Format(
                    "hud.skills.tip_cost_mp",
                    new TextArg("mp_pct", mpPct),
                    new TextArg("mp", mpFlat),
                    new TextArg("cd", curSpec.CooldownSeconds, decimals: 1));
        }

        string? proc = skill.ProcEffectKey is { Length: > 0 } procKey
            ? _tipProc.Format(
                "hud.skills.tip_proc",
                new TextArg("effect", _statusNames.Text(procKey, procKey)),
                new TextArg("chance", (int)MathF.Round(skill.ProcChance * 100f)),
                new TextArg("level", curSpec.ProcLevel))
            : null;

        string progress = this.FormatProgress(world, skill, rank);

        text = new TooltipTextBlock(header, summary, power, cost, proc, progress);

        float s = layout.Scale;
        float tipScale = 0.82f * layout.TextScale;
        float tipW = MathF.Round(286f * s * layout.TextScale);
        float padX = MathF.Round(10f * s);
        float padY = MathF.Round(8f * s);
        float gap = MathF.Round(3f * s);
        float innerW = tipW - (padX * 2f);

        float totalH = (padY * 2f)
            + font.MeasureString(header, innerW, wordWrap: true, tipScale).Height + gap
            + font.MeasureString(summary, innerW, wordWrap: true, tipScale).Height + gap
            + font.MeasureString(power, innerW, wordWrap: true, tipScale).Height + gap
            + font.MeasureString(cost, innerW, wordWrap: true, tipScale).Height + gap
            + (proc is not null ? font.MeasureString(proc, innerW, wordWrap: true, tipScale).Height + gap : 0f)
            + font.MeasureString(progress, innerW, wordWrap: true, tipScale).Height;

        float tx = Math.Clamp(mouseScreenPos.Value.X + MathF.Round(16f * s), 12f, MathF.Max(12f, viewportWidth - tipW - 12f));
        float ty = Math.Clamp(mouseScreenPos.Value.Y - totalH - MathF.Round(10f * s), 12f, MathF.Max(12f, viewportHeight - totalH - 12f));
        tipRect = new RectangleF(tx, ty, tipW, MathF.Ceiling(totalH));
        return true;
    }

    private string FormatProgress(IWorldCombatView world, SkillDefinition skill, byte rank)
    {
        if (rank == 0)
        {
            if (skill.IsPassive)
            {
                int unlockCost = world.GetSkillUpgradeCost(0, isPassive: true);
                return _tipProgress.Format("hud.skills.tip_unlock_passive", new TextArg("level", skill.MinLevel), new TextArg("cost", unlockCost));
            }

            string scrollName = _scrollNames.Text(skill.UnlockScrollCode, skill.UnlockScrollCode);
            return world.LocalPlayerLevel < skill.MinLevel
                ? _tipProgress.Format("hud.skills.tip_unlock_lvl", new TextArg("level", skill.MinLevel), new TextArg("scroll", scrollName))
                : _tipProgress.Format("hud.skills.tip_unlock_scroll", new TextArg("scroll", scrollName));
        }

        if (rank >= skill.MaxRank)
        {
            return GameText.Get("hud.skills.tip_max_rank");
        }

        SkillSpec nextSpec = skill.EvaluateRank((byte)(rank + 1));
        int costSp = world.GetSkillUpgradeCost(rank, skill.IsPassive);
        bool isRestore = nextSpec.SelfHealRatio > 0f || nextSpec.StaminaRestoreRatio > 0f;
        int nextVal = skill.IsPassive
            ? (int)MathF.Round((nextSpec.DamageMultiplier - 1f) * 100f)
            : (isRestore
                ? (int)MathF.Round(MathF.Max(nextSpec.SelfHealRatio, nextSpec.StaminaRestoreRatio) * 100f)
                : (int)MathF.Round(nextSpec.DamageMultiplier * 100f));
        return _tipProgress.Format(
            skill.IsPassive ? "hud.skills.tip_next_rank_passive" : (isRestore ? "hud.skills.tip_next_rank_restore" : "hud.skills.tip_next_rank"),
            new TextArg("next", rank + 1),
            new TextArg("max", skill.MaxRank),
            new TextArg("val", nextVal),
            new TextArg("cost", costSp));
    }

    private static bool TryFindHoveredSkill(
        in PlayerModalLayout layout,
        Vector2 mousePos,
        List<SkillDefinition> allSkills,
        List<SkillDefinition> tabSkills,
        ushort[] equippedSlots,
        bool showPassives,
        out SkillDefinition found)
    {
        for (int i = 0; i < tabSkills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            if (ClassSkillsLayout.GetCardRect(in layout, i).Contains(mousePos))
            {
                found = tabSkills[i];
                return true;
            }
        }

        if (!showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                ushort eqId = equippedSlots[b];
                if (eqId != 0 && ClassSkillsLayout.GetBarSlotRect(in layout, b).Contains(mousePos) && TryFindSkill(allSkills, eqId, out found))
                {
                    return true;
                }
            }
        }

        found = null!;
        return false;
    }

    private static bool TryFindSkill(List<SkillDefinition> list, ushort skillId, out SkillDefinition found)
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
