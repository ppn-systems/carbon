// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Skill Master NPC timed training modal (ADR-080): trains all 15 active and passive skills across 7 ranks using
/// Potential + time, allows skipping remaining time with Diamonds or cancelling, and switches to the Diamond Tome Shop.
/// </summary>
internal sealed class SkillMasterModalWidget
{
    public enum ActionKind : byte
    {
        None = 0,
        StartTraining = 1,
        SkipWithDiamonds = 2,
        CancelTraining = 3,
        OpenTomeShop = 4,
    }

    private readonly SkillTabs _tabs = new();
    private readonly SkillTooltipBuilder _tooltip = new();
    private readonly CachedLabel<(ulong Power, ulong Potential, long Diamonds, int Language)> _wallet = new();
    private readonly CachedText[] _rankLines = CachedText.CreateArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedLabel<(ulong Power, ulong Potential, int Seconds, int Language)>[] _costLines =
        CachedLabel<(ulong Power, ulong Potential, int Seconds, int Language)>.Rows(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedLabel<int>[] _remaining = CachedLabel<int>.Rows(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedLabel<(string Name, byte Rank, int Seconds, int Language)> _bannerText = new();
    private readonly CachedLabel<(int Diamonds, int Language)> _skipBtnText = new();
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly ushort[] _noSlots = new ushort[HudBarLayout.SkillBarSlotCount];

    public static bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return GetCloseRect(in layout).Contains(mousePos);
    }

    public ActionKind TryHandleClick(IWorldReadModel world, Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort skillId)
    {
        skillId = 0;
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);

        if (_tabs.TrySwitch(mousePos, in layout))
        {
            return ActionKind.None;
        }

        if (GetShopButtonRect(in layout).Contains(mousePos))
        {
            return ActionKind.OpenTomeShop;
        }

        if (world.LocalTrainingSkillId != 0)
        {
            if (GetSkipButtonRect(in layout).Contains(mousePos))
            {
                if (!CanPaySkip(world))
                {
                    return ActionKind.None;
                }

                skillId = world.LocalTrainingSkillId;
                return ActionKind.SkipWithDiamonds;
            }

            if (GetCancelButtonRect(in layout).Contains(mousePos))
            {
                skillId = world.LocalTrainingSkillId;
                return ActionKind.CancelTraining;
            }
        }

        _tabs.Populate(world);
        ProgressionConfig? cfg = world.Progression?.Current;
        bool isTrainingAny = world.LocalTrainingSkillId != 0;
        for (int i = 0; i < _tabs.Shown.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            if (!ClassSkillsLayout.GetTrainButtonRect(in layout, i).Contains(mousePos))
            {
                continue;
            }

            if (isTrainingAny)
            {
                return ActionKind.None;
            }

            SkillDefinition skill = _tabs.Shown[i];
            byte rank = world.GetSkillRank(skill.Id);
            if (rank >= skill.MaxRank || cfg is null)
            {
                return ActionKind.None;
            }

            if (!cfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong reqPower, out ulong tnCost, out _, out _, out _))
            {
                return ActionKind.None;
            }

            if (world.IsLocalPlayerCreative || (world.LocalPlayerPower >= reqPower && world.LocalPlayerPotential >= tnCost))
            {
                skillId = skill.Id;
                return ActionKind.StartTraining;
            }

            return ActionKind.None;
        }

        return ActionKind.None;
    }

    /// <summary>Lists everything of the window that the keyboard reaches.</summary>
    public static void CollectFocus(HudFocusTargets targets, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        targets.Add(ClassSkillsLayout.GetTabRect(in layout, 0));
        targets.Add(ClassSkillsLayout.GetTabRect(in layout, 1));
        for (int i = 0; i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            targets.Add(ClassSkillsLayout.GetTrainButtonRect(in layout, i));
        }

        targets.Add(GetShopButtonRect(in layout));
        targets.Add(GetCancelButtonRect(in layout));
        targets.Add(GetSkipButtonRect(in layout));
        targets.Add(GetCloseRect(in layout));
    }

    public void Render(in HudWindowFrame f, bool pointerDown)
    {
        _tabs.Populate(f.World);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawSkin(in f, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        this.DrawGeometry(f.Geometry, f.World, f.ViewportWidth, f.ViewportHeight);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(f.SpriteBatch, f.Fonts.Ui, f.World, f.ViewportWidth, f.ViewportHeight);
        f.SpriteBatch.End();

        _tooltip.Fonts = f.Fonts;
        f.Geometry.Begin(f.ScreenProj);
        _tooltip.DrawGeometry(f.Geometry, f.World, _tabs.All, _tabs.Shown, _noSlots, showPassives: true, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _tooltip.DrawText(f.SpriteBatch, f.Fonts, f.World, _tabs.All, _tabs.Shown, _noSlots, showPassives: true, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();
    }

    private void DrawSkin(in HudWindowFrame f, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        NineSliceUiSkin skin = f.Skin;
        IWorldReadModel world = f.World;
        Vector2? mouseScreenPos = f.Mouse;
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(f.ViewportWidth, f.ViewportHeight);
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        RectangleF closeRect = GetCloseRect(in layout);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in closeRect, mouseScreenPos, pointerDown), layout.Scale);
        _tabs.DrawSkin(spriteBatch, skin, in layout, f.AnimTime, f.ReduceMotion);

        RectangleF shopRect = GetShopButtonRect(in layout);
        UiButton.Draw(spriteBatch, skin, in shopRect, UiButtonKind.Secondary, UiButton.Resolve(in shopRect, mouseScreenPos, pointerDown));

        ProgressionConfig? cfg = world.Progression?.Current;
        bool isTrainingAny = world.LocalTrainingSkillId != 0;
        for (int i = 0; i < _tabs.Shown.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _tabs.Shown[i];
            byte rank = world.GetSkillRank(skill.Id);
            bool isThisTraining = world.LocalTrainingSkillId == skill.Id;
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);

            bool hover = mouseScreenPos is { } at && cardRect.Contains(at);
            UiRow.Draw(spriteBatch, skin, in cardRect, hover, chosen: isThisTraining);

            RectangleF iconSocket = ClassSkillsLayout.GetIconSocketRect(in layout, i);
            UiRow.Draw(spriteBatch, skin, in iconSocket, hover: false);

            bool canTrain = !isTrainingAny && rank < skill.MaxRank && cfg is not null && !LacksRequirement(world, cfg, skill, rank) &&
                cfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out _, out _, out _, out _, out _);
            RectangleF btnRect = ClassSkillsLayout.GetTrainButtonRect(in layout, i);
            UiButton.Draw(spriteBatch, skin, in btnRect, UiButtonKind.Primary, UiButton.Resolve(in btnRect, mouseScreenPos, pointerDown, canTrain));
        }

        if (isTrainingAny)
        {
            RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
            UiSurface.DrawCard(spriteBatch, skin, in strip);
            RectangleF skipRect = GetSkipButtonRect(in layout);
            UiButton.Draw(spriteBatch, skin, in skipRect, UiButtonKind.Primary, UiButton.Resolve(in skipRect, mouseScreenPos, pointerDown, CanPaySkip(world)));
            RectangleF cancelRect = GetCancelButtonRect(in layout);
            UiButton.Draw(spriteBatch, skin, in cancelRect, UiButtonKind.Danger, UiButton.Resolve(in cancelRect, mouseScreenPos, pointerDown));
        }
    }

    /// <summary>Whether the next rank asks for more power or Potential than the character has; the card marks it.</summary>
    internal static bool LacksRequirement(IWorldReadModel world, ProgressionConfig cfg, SkillDefinition skill, byte rank) =>
        !world.IsLocalPlayerCreative && rank < skill.MaxRank &&
        cfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong power, out ulong potential, out _, out _, out _) &&
        (world.LocalPlayerPower < power || world.LocalPlayerPotential < potential);

    /// <summary>Gets the diamonds that finishing the running training now would take, as the server counts them.</summary>
    internal static int SkipCost(IWorldReadModel world)
    {
        ProgressionConfig? cfg = world.Progression?.Current;
        if (cfg is null || !world.Skills.Current.TryGet(world.LocalTrainingSkillId, out SkillDefinition? skill))
        {
            return 0;
        }

        long remaining = Math.Max(0L, world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return cfg.SkillTraining.ComputeRemainingSkipDiamonds(world.LocalTrainingTargetRank, skill.TrainingTier, remaining);
    }

    /// <summary>Whether the diamonds cover finishing now; the button is greyed when they do not.</summary>
    internal static bool CanPaySkip(IWorldReadModel world) => world.IsLocalPlayerCreative || world.LocalPlayerDiamonds >= SkipCost(world);

    private void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        UiWindowFrame.DrawCloseGlyph(batch, in window, layout.Scale);
        for (int i = 0; i < _tabs.Shown.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _tabs.Shown[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF iconSocket = ClassSkillsLayout.GetIconSocketRect(in layout, i);
            Vector2 center = new(iconSocket.X + (iconSocket.Width * 0.5f), iconSocket.Y + (iconSocket.Height * 0.5f));
            SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, center, SkillGlyphRenderer.ResolveAccentColor(skill), rank > 0, tier);
        }
    }

    private void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont uiFont,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        ColorRgba black = UiPalette.TextOutline;

        RectangleF shopRect = GetShopButtonRect(in layout);
        float titleLeft = layout.ContentX;
        UiWindowFrame.DrawTitle(spriteBatch, uiFont, GameText.Get("skill_master.title"), titleLeft, layout.Oy, MathF.Round(200f * s), s);
        string statusText = _wallet.Get(
            (world.LocalPlayerPower, world.LocalPlayerPotential, world.LocalPlayerDiamonds, GameText.Current.Version),
            static k => GameText.Format(
                "skill_master.wallet",
                new TextArg("power", PowerNumberFormatter.FormatCompact(k.Power)),
                new TextArg("tn", PowerNumberFormatter.FormatCompact(k.Potential)),
                new TextArg("diamonds", PowerNumberFormatter.FormatCompact((ulong)Math.Max(0L, k.Diamonds)))));
        float statusWidth = MathF.Min(uiFont.MeasureString(statusText, scale: UiMetrics.BodyScale).Width, StatusWidth(in layout));
        RectangleF tabs = ClassSkillsLayout.GetTabBounds(in layout);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            statusText,
            new Vector2(layout.ContentX + layout.ContentW - statusWidth, tabs.Y + MathF.Round(6f * s)),
            StatusWidth(in layout),
            world.LocalPlayerPotential > 0UL ? UiPalette.TextWarm : UiPalette.TextMuted,
            black,
            UiMetrics.BodyScale);
        UiButton.DrawLabel(spriteBatch, uiFont, GameText.Get("skill_master.shop_btn"), in shopRect, UiButtonState.Normal);

        _tabs.DrawText(spriteBatch, uiFont, in layout);

        ProgressionConfig? cfg = world.Progression?.Current;
        bool isTrainingAny = world.LocalTrainingSkillId != 0;
        for (int i = 0; i < _tabs.Shown.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _tabs.Shown[i];
            byte rank = world.GetSkillRank(skill.Id);
            RectangleF btnRect = ClassSkillsLayout.GetTrainButtonRect(in layout, i);
            RectangleF text = ClassSkillsLayout.GetCardTextRect(in layout, i);

            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                uiFont,
                _rankLines[i].Format(
                    "hud.skills.rank_line",
                    new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
                    new TextArg("rank", rank),
                    new TextArg("max", skill.MaxRank)),
                new Vector2(text.X, text.Y + 6f),
                btnRect.X - text.X - UiMetrics.Space1,
                rank > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary,
                black,
                UiMetrics.BodyScale);

            // The hover card says the whole of it.
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                uiFont,
                _skillSummaries.Text(skill.Code, skill.Summary),
                new Vector2(text.X, text.Y + 28f),
                text.Width,
                UiPalette.TextMuted,
                black,
                UiMetrics.CaptionScale);

            string btnLabel = GameText.Get("skill_master.train_btn");
            bool actionable = false;
            if (world.LocalTrainingSkillId == skill.Id)
            {
                int remSec = (int)Math.Max(0L, (world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 999L) / 1000L);
                btnLabel = _remaining[i].Get(remSec, static v => PowerNumberFormatter.FormatDuration(v));
            }
            else if (rank >= skill.MaxRank)
            {
                btnLabel = GameText.Get("hud.skills.max");
            }
            else if (cfg is not null && cfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong reqPower, out ulong tnCost, out int durSec, out _, out _))
            {
                string reqLine = _costLines[i].Get(
                    (reqPower, tnCost, durSec, GameText.Current.Version),
                    static k => GameText.Format(
                        "skill_master.req_line",
                        new TextArg("power", PowerNumberFormatter.FormatCompact(k.Power)),
                        new TextArg("tn", PowerNumberFormatter.FormatCompact(k.Potential)),
                        new TextArg("time", PowerNumberFormatter.FormatDuration(k.Seconds))));
                bool lacks = LacksRequirement(world, cfg, skill, rank);
                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    uiFont,
                    reqLine,
                    new Vector2(text.X, text.Y + 45f),
                    text.Width,
                    lacks ? UiPalette.DangerText : UiPalette.TextPrimary,
                    black,
                    UiMetrics.CaptionScale);

                actionable = !isTrainingAny && !lacks;
            }

            UiButton.DrawLabel(spriteBatch, uiFont, btnLabel, in btnRect, actionable ? UiButtonState.Normal : UiButtonState.Disabled, UiMetrics.CaptionScale);
        }

        if (isTrainingAny && world.Skills.Current.TryGet(world.LocalTrainingSkillId, out SkillDefinition? trDef))
        {
            RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
            long remMs = Math.Max(0L, world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            int remSec = (int)((remMs + 999L) / 1000L);
            int diamonds = SkipCost(world);
            string banner = _bannerText.Get(
                (_skillNames.Text(trDef.Code, trDef.DisplayName), world.LocalTrainingTargetRank, remSec, GameText.Current.Version),
                static k => GameText.Format(
                    "skill_master.training_banner",
                    new TextArg("name", k.Name),
                    new TextArg("rank", k.Rank),
                    new TextArg("time", PowerNumberFormatter.FormatDuration(k.Seconds))));
            RectangleF skipRect = GetSkipButtonRect(in layout);
            float bannerW = skipRect.X - strip.X - MathF.Round(18f * s);
            _ = TwoLineText.Draw(
                spriteBatch,
                uiFont,
                banner,
                new RectangleF(strip.X + UiMetrics.Space3, strip.Y + 11f, bannerW, 36f),
                UiPalette.TextWarm,
                scale: UiMetrics.BodyScale);

            string skipText = _skipBtnText.Get(
                (diamonds, GameText.Current.Version),
                static k => GameText.Format("skill_master.skip_btn", new TextArg("diamonds", k.Diamonds.ToString(CultureInfo.InvariantCulture))));
            UiButton.DrawLabel(spriteBatch, uiFont, skipText, in skipRect, CanPaySkip(world) ? UiButtonState.Normal : UiButtonState.Disabled);
            RectangleF cancelRect = GetCancelButtonRect(in layout);
            UiButton.DrawLabel(spriteBatch, uiFont, GameText.Get("skill_master.cancel_btn"), in cancelRect, UiButtonState.Normal);
        }
    }

    internal static RectangleF GetCloseRect(in PlayerModalLayout layout) =>
        UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale);

    /// <summary>Width of the balances line, right of the tabs on their row.</summary>
    internal static float StatusWidth(in PlayerModalLayout layout) =>
        layout.ContentX + layout.ContentW - ClassSkillsLayout.GetTabBounds(in layout).Right - MathF.Round(UiMetrics.Space2 * layout.Scale);

    internal static RectangleF GetShopButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF close = GetCloseRect(in layout);
        float w = MathF.Round(188f * s);
        float h = MathF.Round(24f * s);
        return new RectangleF(close.X - w - MathF.Round(8f * s), layout.Oy + MathF.Round(7f * s), w, h);
    }

    internal static RectangleF GetCancelButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        float w = MathF.Round(72f * s);
        float h = MathF.Round(30f * s);
        return new RectangleF(strip.Right - w - MathF.Round(10f * s), strip.Y + MathF.Floor((strip.Height - h) * 0.5f), w, h);
    }

    internal static RectangleF GetSkipButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF cancel = GetCancelButtonRect(in layout);
        float w = MathF.Round(144f * s);
        return new RectangleF(cancel.X - w - MathF.Round(8f * s), cancel.Y, w, cancel.Height);
    }
}
