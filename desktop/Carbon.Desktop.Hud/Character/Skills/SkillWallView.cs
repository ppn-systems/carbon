// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Draws the wall of skills: the active ones over the passive ones, one cell each.</summary>
internal sealed class SkillWallView
{
    private readonly IWorldCombatView _combat;

    internal SkillWallView(IWorldCombatView combat) => _combat = combat;

    private const float PipSize = 6f;
    private const float PipGap = 2f;
    private const float GaugeHeight = 3f;

    private readonly DerivedTextCache _names = new("skill.", ".name");
    private readonly List<UiTextLine> _tip = new(1);

    public void DrawSkin(in HudWindowFrame f, in SkillWindowLayout layout, SkillBook book, in SkillDrill drill)
    {
        RectangleF wall = layout.Wall;
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, in wall);
        this.DrawCells(in f, in layout, book, book.Active, passive: false, in drill);
        this.DrawCells(in f, in layout, book, book.Passive, passive: true, in drill);
    }

    public void DrawGeometry(in HudWindowFrame f, in SkillWindowLayout layout, SkillBook book, RankMoments moments, in SkillMomentStyle style)
    {
        this.DrawIcons(in f, in layout, book.Active, passive: false, moments, in style);
        this.DrawIcons(in f, in layout, book.Passive, passive: true, moments, in style);
    }

    public void DrawText(in HudWindowFrame f, in SkillWindowLayout layout)
    {
        this.Title(in f, in layout, passive: false, "hud.skills.tab_active");
        this.Title(in f, in layout, passive: true, "hud.skills.tab_passive");
    }

    /// <summary>Draws the name of the skill whose cell is under the pointer, over everything else.</summary>
    public void DrawTip(in HudWindowFrame f, in SkillWindowLayout layout, SkillBook book)
    {
        if (f.Mouse is not { } mouse ||
            (!TryFind(in layout, book.Active, passive: false, mouse, out SkillDefinition? skill, out RectangleF cell) &&
             !TryFind(in layout, book.Passive, passive: true, mouse, out skill, out cell)))
        {
            return;
        }

        _tip.Clear();
        _tip.Add(new UiTextLine(_names.Text(skill!.Code, skill.DisplayName), UiPalette.TextPrimary));
        float width = MathF.Ceiling(f.Font.MeasureString(_tip[0].Text, scale: UiMetrics.TitleScale).Width) + 24f;
        RectangleF tip = new(MathF.Round(cell.X + ((cell.Width - width) * 0.5f)), cell.Y - 36f, width, 34f);
        f.SpriteBatch.Begin(Graphics.Batching.DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiLineCard.Draw(f.SpriteBatch, f.Skin, in tip, default);
        UiText.DrawCenteredText(f.SpriteBatch, f.Font, _tip[0].Text, in tip, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.TitleScale);
        f.SpriteBatch.End();
    }

    /// <summary>Finds the skill whose cell holds <paramref name="point"/>.</summary>
    public static bool TryFind(in SkillWindowLayout layout, SkillBook book, Vector2 point, out SkillDefinition? skill) =>
        TryFind(in layout, book.Active, passive: false, point, out skill, out _) ||
        TryFind(in layout, book.Passive, passive: true, point, out skill, out _);

    public static void CollectFocus(HudFocusTargets targets, in SkillWindowLayout layout, SkillBook book)
    {
        for (int i = 0; i < book.Active.Count; i++)
        {
            targets.AddFixed(layout.SkillCell(passive: false, i));
        }

        for (int i = 0; i < book.Passive.Count; i++)
        {
            targets.AddFixed(layout.SkillCell(passive: true, i));
        }
    }

    private static bool TryFind(
        in SkillWindowLayout layout, List<SkillDefinition> skills, bool passive, Vector2 point, out SkillDefinition? skill, out RectangleF cell)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            cell = layout.SkillCell(passive, i);
            if (cell.Contains(point))
            {
                skill = skills[i];
                return true;
            }
        }

        skill = null;
        cell = default;
        return false;
    }

    private void DrawCells(
        in HudWindowFrame f, in SkillWindowLayout layout, SkillBook book, List<SkillDefinition> skills, bool passive, in SkillDrill drill)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            RectangleF cell = layout.SkillCell(passive, i);
            bool chosen = book.Chosen?.Id == skills[i].Id;
            bool hover = f.Mouse is { } at && cell.Contains(at);
            f.Skin.DrawFill(f.SpriteBatch, in cell, chosen ? UiPalette.CardLight : hover ? UiPalette.GlassCell : UiPalette.GlassCard);
            if (chosen)
            {
                f.Skin.DrawRing(f.SpriteBatch, in cell, 2f, UiPalette.Ember);
            }

            if (drill.SkillId == skills[i].Id)
            {
                float height = layout.Units(GaugeHeight);
                UiGauge.Draw(f.SpriteBatch, f.Skin, new RectangleF(cell.X + layout.Units(6f), cell.Bottom - height - layout.Units(1f), cell.Width - layout.Units(12f), height), drill.Share, UiPalette.GaugeFill);
            }
        }
    }

    private void DrawIcons(
        in HudWindowFrame f, in SkillWindowLayout layout, List<SkillDefinition> skills, bool passive, RankMoments moments, in SkillMomentStyle style)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            SkillDefinition skill = skills[i];
            byte rank = _combat.Growth.GetSkillRank(skill.Id);
            RectangleF cell = layout.SkillCell(passive, i);
            Vector2 center = new(cell.X + MathF.Round(cell.Width * 0.5f), cell.Y + layout.Units(30f));
            ColorRgba accent = SkillGlyphRenderer.ResolveAccentColor(skill);
            SkillGlyphRenderer.Draw(f.Geometry, skill.AnimArchetype, center, accent, rank > 0, SkillDefinition.ResolveTier(Math.Max((byte)1, rank)), 1.5f * layout.Scale);
            float size = layout.Units(PipSize);
            float gap = layout.Units(PipGap);
            float left = MathF.Round(cell.X + ((cell.Width - SkillPips.Width(skill.MaxRank, size, gap)) * 0.5f));
            SkillPips.Draw(f.Geometry, left, cell.Y + layout.Units(58f), size, gap, rank, skill.MaxRank, accent, moments.PipSwell(skill.Id, f.AnimTime, style.ReduceMotion));
            if (rank == 0)
            {
                float mark = layout.Units(14f);
                UiGlyphs.DrawLocked(f.Geometry, new RectangleF(cell.Right - mark - 4f, cell.Y + 4f, mark, mark));
            }
        }
    }

    private void Title(in HudWindowFrame f, in SkillWindowLayout layout, bool passive, string key)
    {
        RectangleF title = layout.SectionTitle(passive);
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, GameText.Get(key), new Vector2(title.X, title.Y + 2f), title.Width, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);
    }
}
