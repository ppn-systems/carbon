// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The hover card of the skill bar: name, kind and rank, the facts of <see cref="SkillFacts"/>, what the next rank asks
/// for and the summary. Lines are cached until something they say changes, so hovering does not allocate every frame.
/// </summary>
internal sealed class SkillTooltipBuilder
{
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly SkillFacts _facts = new();
    private readonly List<UiTextLine> _lines = new(12);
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
    public void DrawPanel(GeometryBatch batch, in RectangleF anchor, int viewportWidth, int viewportHeight, in RectangleF keepClear, float minX)
    {
        if (this.Fonts is not { } fonts || _key.Skill is not { } skill)
        {
            return;
        }

        RectangleF tip = this.Place(fonts, in anchor, viewportWidth, viewportHeight, in keepClear, minX);
        UiLineCard.Draw(batch, in tip, SkillGlyphRenderer.ResolveAccentColor(skill));
    }

    /// <summary>Draws the built lines where <see cref="DrawPanel"/> puts its panel.</summary>
    public void DrawLines(
        SpriteBatch spriteBatch, GameFontSet fonts, in RectangleF anchor, int viewportWidth, int viewportHeight, in RectangleF keepClear, float minX)
    {
        this.Fonts = fonts;
        RectangleF tip = this.Place(fonts, in anchor, viewportWidth, viewportHeight, in keepClear, minX);
        UiLineCard.DrawText(spriteBatch, fonts, _lines, in tip);
    }

    private RectangleF Place(GameFontSet fonts, in RectangleF anchor, int viewportWidth, int viewportHeight, in RectangleF keepClear, float minX)
    {
        RectangleF tip = UiLineCard.Place(_lines, fonts, in anchor, viewportWidth, viewportHeight, in keepClear);
        return new RectangleF(MathF.Max(tip.X, minX), tip.Y, tip.Width, tip.Height);
    }

    private void Build(SkillDefinition skill, byte rank, float maxMana, float maxStamina, ProgressionConfig? progression)
    {
        _lines.Clear();
        _lines.Add(new UiTextLine(_skillNames.Text(skill.Code, skill.DisplayName), rank > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary, GameFontRole.Ui));
        _lines.Add(new UiTextLine(
            GameText.Format(
                skill.IsPassive ? "hud.skills.tip_kind_passive" : "hud.skills.tip_kind_active",
                new TextArg("rank", rank),
                new TextArg("max", skill.MaxRank)),
            UiPalette.TextMuted));

        _ = _facts.Update(skill, rank, maxMana, maxStamina);
        for (int i = 0; i < _facts.Lines.Count; i++)
        {
            SkillFact fact = _facts.Lines[i];
            TextArg label = new("label", GameText.Get(fact.Label));
            TextArg now = new("now", fact.Now);
            string text = fact.Next.Length > 0
                ? GameText.Format("hud.skills.tip_fact_next", label, now, new TextArg("next", fact.Next))
                : GameText.Format("hud.skills.tip_fact", label, now);
            _lines.Add(new UiTextLine(text, fact.IsEffect ? EnchantGlint.Violet : UiPalette.TextPrimary, GameFontRole.Numeric));
        }

        this.AddNeed(progression, skill, rank);
        _lines.Add(new UiTextLine(_skillSummaries.Text(skill.Code, skill.Summary), UiPalette.TextMuted));
    }

    // What the next rank asks for; nothing before the training table is synced.
    private void AddNeed(ProgressionConfig? progression, SkillDefinition skill, byte rank)
    {
        if (rank >= skill.MaxRank)
        {
            _lines.Add(new UiTextLine(GameText.Get("hud.skills.highest"), UiPalette.TextWarm));
            return;
        }

        if (progression is null ||
            !progression.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong power, out ulong potential, out int seconds, out _, out int scrolls))
        {
            return;
        }

        _lines.Add(new UiTextLine(
            GameText.Format("hud.skills.tip_need", TextArg.Compact("power", power), TextArg.Compact("tn", potential)),
            UiPalette.TextMuted));
        _lines.Add(new UiTextLine(
            GameText.Plural("hud.skills.tip_train_time", scrolls, new TextArg("time", DurationTextFormatter.Format(seconds)), new TextArg("scrolls", scrolls)),
            UiPalette.TextMuted));
    }
}
