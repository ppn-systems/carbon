// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Draws the block under a skill's facts: what the next rank asks for, or the training under way.</summary>
internal sealed class SkillNeedView
{
    private readonly IWorldCombatView _combat;

    internal SkillNeedView(IWorldCombatView combat) => _combat = combat;

    private readonly CachedText _title = new();
    private readonly CachedLabel<(ulong Have, ulong Need, int Language)> _power = new();
    private readonly CachedLabel<(ulong Have, ulong Need, int Language)> _potential = new();
    private readonly CachedLabel<(byte Rank, int Seconds, int Language)> _drill = new();
    private (int Seconds, int Scrolls, int Language) _timeKey;
    private string _time = string.Empty;

    /// <summary>Writes what the next rank asks for, and keeps the crosses of what is short in <paramref name="signs"/>.</summary>
    public void DrawText(in HudWindowFrame f, in SkillWindowLayout layout, SkillDefinition skill, byte rank, UiGlyphQueue signs, bool isOwnWorld = false)
    {
        SkillNeed need = SkillNeed.Of(_combat, skill, rank);
        if (need.Next.Verdict == SkillRankVerdict.HighestRank)
        {
            this.Left(in f, layout.Need(0), GameText.Get("hud.skills.highest"), UiPalette.TextWarm);
            return;
        }

        if (!need.Listed)
        {
            return;
        }

        this.Left(in f, layout.Need(0), _title.Format("hud.skills.need_rank", new TextArg("rank", rank + 1)), UiPalette.TextWarm);
        this.Pair(in f, layout.Need(1), "hud.skills.need_power", this.Power(in need), need.LacksPower, signs);
        this.Pair(in f, layout.Need(2), "hud.skills.need_potential", this.Potential(in need), need.LacksPotential, signs);
        if (_timeKey != (need.Next.DurationSeconds, need.Next.ScrollCount, GameText.Current.Version))
        {
            _timeKey = (need.Next.DurationSeconds, need.Next.ScrollCount, GameText.Current.Version);
            _time = need.TimeLine();
        }

        this.Left(in f, layout.Need(3), _time, UiPalette.TextMuted);
        if (isOwnWorld)
        {
            this.Left(in f, layout.Need(4), GameText.Get("hud.skills.fighting_teaches"), UiPalette.TextMuted);
        }
    }

    public void DrawDrill(in HudWindowFrame f, in SkillWindowLayout layout, in SkillDrill drill, bool isOwnWorld = false)
    {
        this.Left(
            in f,
            layout.Need(0),
            _drill.Get(
                (drill.Rank, drill.Seconds, GameText.Current.Version),
                static k => GameText.Format("hud.skills.drilling", new TextArg("rank", k.Rank), new TextArg("time", DurationTextFormatter.FormatClock(k.Seconds)))),
            UiPalette.TextWarm);
        if (isOwnWorld)
        {
            this.Left(in f, layout.Need(2), GameText.Get("hud.skills.fighting_teaches"), UiPalette.TextMuted);
        }
    }

    private string Power(in SkillNeed need) => _power.Get((need.Power, need.Next.RequiredPower, GameText.Current.Version), static k => Share(k.Have, k.Need));

    private string Potential(in SkillNeed need) =>
        _potential.Get((need.Potential, need.Next.PotentialCost, GameText.Current.Version), static k => Share(k.Have, k.Need));

    private static string Share(ulong have, ulong need) =>
        GameText.Format("hud.skills.have_of", TextArg.Compact("have", have), TextArg.Compact("need", need));

    private void Pair(in HudWindowFrame f, in RectangleF row, string key, string value, bool lacks, UiGlyphQueue signs)
    {
        this.Left(in f, row, GameText.Get(key), UiPalette.TextMuted);
        float width = f.Font.MeasureString(value, scale: UiMetrics.BodyScale).Width;
        if (lacks)
        {
            signs.Add(UiPixelGlyph.Cross, new Vector2(row.Right - width - 10f, row.Y + (row.Height * 0.4f)), MaterialRow.Missing);
        }

        f.SpriteBatch.DrawOutlinedString(
            f.Font, value, new Vector2(row.Right - width, row.Y), lacks ? UiPalette.TextMuted : UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private void Left(in HudWindowFrame f, in RectangleF row, string text, ColorRgba color) =>
        UiText.DrawTruncatedOutlinedString(f.SpriteBatch, f.Font, text, new Vector2(row.X, row.Y), row.Width, color, UiPalette.TextOutline, UiMetrics.BodyScale);
}
