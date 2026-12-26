// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Crafting.EnhanceLayout;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The notes beside the anvil: which piece, the level step, what it is worth and the chances; after the last blow the
/// new level comes into sight here, and a broken piece fades to its name.
/// </summary>
internal sealed class EnhanceNotesView
{
    private const float NameHeight = 40f;
    private const float PlaceTop = 42f;
    private const float StepTop = 62f;
    private const float ValueTop = 86f;
    private const float ChanceTop = 112f;

    private readonly ForgeEnhancementVfx _vfx;
    private readonly ForgeWork _work;
    private readonly CachedText _name = new();
    private readonly CachedText _place = new();
    private readonly CachedLabel<int> _from = new();
    private readonly CachedLabel<int> _to = new();
    private readonly CachedLabel<int> _turned = new();
    private readonly CachedLabel<int> _stageLevel = new();
    private readonly CachedLabel<(long Value, int Language)> _now = new();
    private readonly CachedLabel<(long Value, int Language)> _next = new();
    private readonly CachedText _durability = new();
    private readonly CachedText _maxLevel = new();
    private readonly CachedLabel<(int Share, int Language)>[] _chances = CachedLabel<(int Share, int Language)>.Rows(ForgeOdds.Outcomes);

    public EnhanceNotesView(ForgeEnhancementVfx vfx, ForgeWork work)
    {
        _vfx = vfx;
        _work = work;
    }

    public void Draw(in ForgeFrame frame, UiGlyphQueue signs, EnhancePlan plan, in ItemSlot item)
    {
        if (!_work.Broken.IsEmpty)
        {
            this.DrawBroken(in frame, _work.Broken, ForgeNumberMotion.FadeSeconds);
            return;
        }

        if (_vfx.HidesItem)
        {
            this.DrawBroken(in frame, item, _vfx.OutcomeSeconds - BrokenPainter.BreaksAt);
            return;
        }

        this.DrawName(in frame, in item, plan.Level, UiPalette.TextPrimary);
        this.DrawPlace(in frame);
        if (this.DrawTurned(in frame))
        {
            return;
        }

        if (plan.Step is null)
        {
            _ = TwoLineText.Draw(
                frame.Window.SpriteBatch,
                frame.Window.Font,
                _maxLevel.Format("forge.max_level", new TextArg("level", frame.Forge.Rules.Enhancement.MaxLevel)),
                Note(in frame, StepTop, NameHeight),
                UiPalette.TextWarm,
                scale: UiMetrics.BodyScale);
            return;
        }

        this.DrawStep(in frame, signs, plan);
        this.DrawChances(in frame, plan.Odds);
    }

    private static Vector2 At(in RectangleF box) => new(box.X, box.Y);

    private static RectangleF Note(in ForgeFrame frame, float top, float height) => GetNoteRect(frame.Forge.Ox, frame.Forge.Oy, top, height);

    private static void Text(in ForgeFrame frame, string text, Vector2 at, ColorRgba color, float scale) =>
        frame.Window.SpriteBatch.DrawOutlinedString(frame.Window.Font, text, at, color, UiPalette.TextOutline, scale);

    private static float Width(BitmapFont font, string text, float scale) => font.MeasureString(text, TextLayoutOptions.Default, scale).Width;

    private void DrawName(in ForgeFrame frame, in ItemSlot item, byte level, ColorRgba color)
    {
        string name = frame.Forge.World.Items.GetDisplayName(item.ItemId);
        if (level > 0)
        {
            name = _name.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", level));
        }

        _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, name, Note(in frame, 0f, NameHeight), color, scale: UiMetrics.BodyScale);
    }

    private void DrawPlace(in ForgeFrame frame)
    {
        int slot = frame.Forge.Slot;
        string place = slot >= PlayerInventoryLayout.BagLimit ? GameText.Get("forge.tag.equipped")
            : slot < PlayerInventoryLayout.HotbarCount ? _place.Format("forge.tag.slot", new TextArg("slot", slot + 1))
            : GameText.Get("forge.tag.bag");
        RectangleF line = Note(in frame, PlaceTop, 16f);
        UiText.DrawTruncatedOutlinedString(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            place,
            new Vector2(line.X, line.Y),
            line.Width,
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.CaptionScale);
    }

    private void DrawBroken(in ForgeFrame frame, in ItemSlot item, float age)
    {
        if (item.IsEmpty)
        {
            return;
        }

        float come = ForgeNumberMotion.Fade(age);
        ColorRgba muted = UiPalette.TextMuted;
        ColorRgba danger = UiPalette.DangerText;
        this.DrawName(in frame, in item, item.UpgradeLevel, muted);
        if (come > 0f)
        {
            Text(in frame, GameText.Get("forge.broken"), At(Note(in frame, StepTop, 0f)), danger with { A = (byte)(danger.A * come) }, UiMetrics.TitleScale);
        }
    }

    // After the last blow of a success or a drop, the new level alone takes the place of the step.
    private bool DrawTurned(in ForgeFrame frame)
    {
        EnhancementOutcome outcome = _vfx.PlayingOutcome;
        float since = outcome switch
        {
            EnhancementOutcome.Success => _vfx.OutcomeSeconds - ForgeEnhancementVfx.NewLevelSeconds,
            EnhancementOutcome.Downgrade => _vfx.OutcomeSeconds - DowngradePainter.TurnsAt,
            EnhancementOutcome.NoChange or EnhancementOutcome.Destroyed or EnhancementOutcome.None => -1f,
            _ => -1f,
        };
        if (since < 0f)
        {
            return false;
        }

        byte level = _vfx.IsPreview
            ? ForgeEnhancementVfx.LevelAfter(outcome, frame.Forge.Item.UpgradeLevel)
            : frame.Forge.World.Forge.LastNewLevel;
        bool gained = outcome == EnhancementOutcome.Success;
        string text = _turned.Get(level, static l => $"+{l}");
        float scale = UiMetrics.TitleScale * (gained ? ForgeNumberMotion.Scale(since, frame.Window.ReduceMotion) : 1f);
        float lift = gained ? 0f : ForgeNumberMotion.Lift(since, frame.Window.ReduceMotion);
        RectangleF line = Note(in frame, StepTop, 0f);
        ColorRgba color = ForgeOutcomeStyle.OutcomeTextColor(outcome);
        Text(in frame, text, new Vector2(line.X, MathF.Floor(line.Y - lift)), color, scale);
        if (gained)
        {
            // The same number stands over the piece.
            RectangleF stage = GetStageRect(frame.Forge.Ox, frame.Forge.Oy);
            string over = _stageLevel.Get(level, static l => $"+{l}");
            float width = Width(frame.Window.Font, over, scale);
            Text(in frame, over, new Vector2(MathF.Floor(stage.X + ((stage.Width - width) * 0.5f)), stage.Y + UiMetrics.Space2), color, scale);
        }

        return true;
    }

    private void DrawStep(in ForgeFrame frame, UiGlyphQueue signs, EnhancePlan plan)
    {
        RectangleF step = Note(in frame, StepTop, 0f);
        this.Arrowed(in frame, signs, _from.Get(plan.Level, static l => $"+{l}"), _to.Get(plan.Level + 1, static l => $"+{l}"), At(step), UiMetrics.TitleScale, UiPalette.TextWarm);
        RectangleF value = Note(in frame, ValueTop, 0f);
        int language = GameText.Current.Version;
        if (!plan.WearOnly)
        {
            string now = _now.Get((plan.ValueNow, language), static k => GameText.Numbers.Percent(k.Value, 0));
            string next = _next.Get((plan.ValueNext, language), static k => GameText.Numbers.Percent(k.Value, 0));
            this.Arrowed(in frame, signs, now, next, At(value), UiMetrics.BodyScale, UiPalette.TextMuted);
            return;
        }

        string label = _durability.Format("forge.durability_step", new TextArg("now", plan.ValueNow));
        Text(in frame, label, At(value), UiPalette.TextMuted, UiMetrics.CaptionScale);
        float x = MathF.Floor(value.X + Width(frame.Window.Font, label, UiMetrics.CaptionScale));
        this.Arrowed(in frame, signs, string.Empty, _next.Get((plan.ValueNext, language), static k => GameText.Numbers.Quantity(k.Value)), new Vector2(x, value.Y), UiMetrics.CaptionScale, UiPalette.TextMuted);
    }

    private void Arrowed(in ForgeFrame frame, UiGlyphQueue signs, string from, string to, Vector2 at, float scale, ColorRgba color)
    {
        BitmapFont font = frame.Window.Font;
        Text(in frame, from, at, color, scale);
        float side = UiPixelGlyphs.Side(frame.Window.Skin.PixelScale);
        float arrow = at.X + Width(font, from, scale) + UiMetrics.Space1;
        signs.Add(
            UiPixelGlyph.ArrowRight,
            new Vector2(MathF.Floor(arrow + (side * 0.5f)), MathF.Floor(at.Y + (font.LineHeight * scale * 0.5f))),
            UiPalette.TextMuted);
        Text(in frame, to, new Vector2(MathF.Floor(arrow + side + UiMetrics.Space1), at.Y), color, scale);
    }

    // The success large with its name, then a line for each other thing that can happen.
    private void DrawChances(in ForgeFrame frame, ForgeOdds odds)
    {
        int language = GameText.Current.Version;
        RectangleF line = Note(in frame, ChanceTop, 24f);
        string success = _chances[0].Get((odds.Success, language), static k => Share(k.Share));
        Text(in frame, success, At(line), ForgeOutcomeStyle.OutcomeTextColor(EnhancementOutcome.Success), UiMetrics.TitleScale);
        float x = MathF.Floor(line.X + Width(frame.Window.Font, success, UiMetrics.TitleScale) + UiMetrics.Space2);
        UiText.DrawTruncatedOutlinedString(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            GameText.Get("forge.chance.success"),
            new Vector2(x, line.Y + 4f),
            line.Right - x,
            UiPalette.TextPrimary,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);

        Span<int> shown = stackalloc int[ForgeOdds.Outcomes];
        int lines = OutcomeLines(odds, shown);
        for (int index = 0; index < lines; index++)
        {
            int i = shown[index];
            float top = OutcomesTop + (index * OutcomePitch);

            string word = GameText.Get(i == 1 ? "forge.chance.no_change" : i == 2 ? "forge.chance.downgrade" : "forge.chance.destroy");
            string share = _chances[i].Get((odds[i], language), static k => Share(k.Share));
            RectangleF row = Note(in frame, top, OutcomePitch);
            float right = MathF.Floor(row.Right - Width(frame.Window.Font, share, UiMetrics.BodyScale));
            UiText.DrawTruncatedOutlinedString(
                frame.Window.SpriteBatch,
                frame.Window.Font,
                word,
                At(row),
                right - row.X - UiMetrics.Space2,
                UiPalette.TextMuted,
                UiPalette.TextOutline,
                UiMetrics.BodyScale);
            Text(in frame, share, new Vector2(right, row.Y), i == 1 ? UiPalette.TextPrimary : i == 2 ? ForgeOutcomeStyle.Downgrade : UiPalette.DangerText, UiMetrics.BodyScale);
        }
    }

    /// <summary>Writes into <paramref name="lines"/> the outcomes other than the success that can happen, and gives how many.</summary>
    internal static int OutcomeLines(ForgeOdds odds, Span<int> lines)
    {
        int count = 0;
        for (int i = 1; i < ForgeOdds.Outcomes; i++)
        {
            if (odds[i] > 0)
            {
                lines[count++] = i;
            }
        }

        return count;
    }

    // A decimal only where there is one.
    private static string Share(int thousandths) => GameText.Numbers.Percent(thousandths / 10d, thousandths % 10 == 0 ? 0 : 1);
}
