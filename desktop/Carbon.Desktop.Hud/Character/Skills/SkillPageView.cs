// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Draws the page of the chosen skill: what it is, what it does now and next, and what the next rank asks for.</summary>
internal sealed class SkillPageView
{
    private readonly IWorldCombatView _combat;

    internal SkillPageView(IWorldCombatView combat)
    {
        _combat = combat;
        _need = new SkillNeedView(combat);
    }

    private const float PipSize = 8f;
    private const float PipGap = 3f;

    private readonly DerivedTextCache _names = new("skill.", ".name");
    private readonly DerivedTextCache _summaries = new("skill.", ".summary");
    private readonly SkillFacts _facts = new();
    private readonly SkillNeedView _need;
    private readonly CachedText _rank = new();
    private readonly UiGlyphQueue _signs = new();

    public void DrawSkin(in HudWindowFrame f, in SkillWindowLayout layout, SkillDefinition skill, in SkillDrill drill)
    {
        RectangleF page = layout.Page;
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, in page);
        RectangleF well = layout.Well;
        f.Skin.DrawFill(f.SpriteBatch, in well, UiPalette.SlotFill);
        if (drill.SkillId == skill.Id)
        {
            UiGauge.Draw(f.SpriteBatch, f.Skin, layout.DrillGauge, drill.Share, UiPalette.GaugeFill);
        }
    }

    public void DrawGeometry(
        in HudWindowFrame f, in SkillWindowLayout layout, SkillDefinition skill, RankMoments moments, in SkillMomentStyle style)
    {
        byte rank = _combat.Growth.GetSkillRank(skill.Id);
        ColorRgba accent = SkillGlyphRenderer.ResolveAccentColor(skill);
        RectangleF well = layout.Well;
        Vector2 center = new(well.X + MathF.Round(well.Width * 0.5f), well.Y + MathF.Round(well.Height * 0.5f));
        SkillGlyphRenderer.Draw(f.Geometry, skill.AnimArchetype, center, accent, rank > 0, SkillDefinition.ResolveTier(Math.Max((byte)1, rank)), 2.5f * layout.Scale);
        if (style.Rings)
        {
            moments.DrawRing(f.Geometry, skill.Id, center, well.Width * 0.5f, f.AnimTime, style.ReduceMotion, style.ReduceFlashes);
        }

        RectangleF ranks = layout.Ranks;
        SkillPips.Draw(
            f.Geometry, ranks.X, ranks.Y, layout.Units(PipSize), layout.Units(PipGap), rank, skill.MaxRank, accent,
            moments.PipSwell(skill.Id, f.AnimTime, style.ReduceMotion));
    }

    public void DrawText(in HudWindowFrame f, in SkillWindowLayout layout, SkillDefinition skill, in SkillDrill drill, bool isOwnWorld = false)
    {
        byte rank = _combat.Growth.GetSkillRank(skill.Id);
        RectangleF name = layout.Name;
        _ = TwoLineText.Draw(
            f.SpriteBatch, f.Font, _names.Text(skill.Code, skill.DisplayName), in name, rank > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary,
            scale: UiMetrics.TitleScale);
        this.Line(in f, GameText.Get(skill.IsPassive ? "hud.skills.kind_passive" : "hud.skills.kind_active"), layout.Kind, UiPalette.TextMuted);

        RectangleF ranks = layout.Ranks;
        float left = ranks.X + SkillPips.Width(skill.MaxRank, layout.Units(PipSize), layout.Units(PipGap)) + layout.Units(UiMetrics.Space2);
        string held = rank > 0
            ? _rank.Format("hud.skills.rank", new TextArg("rank", rank), new TextArg("max", skill.MaxRank))
            : GameText.Get("hud.skills.unlearned");
        this.Line(in f, held, new RectangleF(left, ranks.Y - 4f, ranks.Right - left, 18f), rank > 0 ? UiPalette.TextWarm : UiPalette.TextMuted);

        this.DrawFacts(in f, in layout, skill, rank);
        RectangleF summary = layout.Summary;
        _ = TwoLineText.Draw(f.SpriteBatch, f.Font, _summaries.Text(skill.Code, skill.Summary), in summary, UiPalette.TextMuted);
        if (drill.SkillId == skill.Id)
        {
            _need.DrawDrill(in f, in layout, in drill, isOwnWorld);
        }
        else
        {
            _need.DrawText(in f, in layout, skill, rank, _signs, isOwnWorld);
        }

        _signs.Draw(f.SpriteBatch, f.Skin);
    }

    private void DrawFacts(in HudWindowFrame f, in SkillWindowLayout layout, SkillDefinition skill, byte rank)
    {
        _ = _facts.Update(skill, rank, _combat.LocalPlayerMaxMana, _combat.LocalPlayerMaxStamina);
        for (int i = 0; i < _facts.Lines.Count; i++)
        {
            SkillFactRow.Draw(in f, layout.Fact(i), _facts.Lines[i], _signs);
        }
    }

    private void Line(in HudWindowFrame f, string text, in RectangleF box, ColorRgba color) =>
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, text, new Vector2(box.X, box.Y), box.Width, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
}
