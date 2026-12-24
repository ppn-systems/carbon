// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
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

    private readonly List<SkillDefinition> _allSkills = new(16);
    private readonly List<SkillDefinition> _skills = new(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText _statusHeader = new();
    private long _diamonds = -1L;
    private string _diamondsText = string.Empty;
    private readonly CachedText[] _rankLines = CachedText.CreateArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText[] _details = CachedText.CreateArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText[] _costLines = CachedText.CreateArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText _bannerText = new();
    private readonly CachedText _skipBtnText = new();
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private bool _showPassives;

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

        if (ClassSkillsLayout.GetTabRect(in layout, 0).Contains(mousePos))
        {
            _showPassives = false;
            return ActionKind.None;
        }

        if (ClassSkillsLayout.GetTabRect(in layout, 1).Contains(mousePos))
        {
            _showPassives = true;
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

        this.PopulateTabSkills(world);
        ProgressionConfig? cfg = world.Progression?.Current;
        bool isTrainingAny = world.LocalTrainingSkillId != 0;
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            if (!ClassSkillsLayout.GetTrainButtonRect(in layout, i).Contains(mousePos))
            {
                continue;
            }

            if (isTrainingAny)
            {
                return ActionKind.None;
            }

            SkillDefinition skill = _skills[i];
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

    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin uiSkin,
        BitmapFont uiFont,
        in Matrix4x4 screenProj,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool pointerDown = false)
    {
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        this.DrawGeometry(geometryBatch, world, viewportWidth, viewportHeight);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(spriteBatch, uiFont, world, viewportWidth, viewportHeight);
        spriteBatch.End();
    }

    private void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool pointerDown)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        RectangleF closeRect = GetCloseRect(in layout);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in closeRect, mouseScreenPos, pointerDown), layout.Scale);
        this.PopulateTabSkills(world);

        RectangleF shopRect = GetShopButtonRect(in layout);
        UiButton.Draw(spriteBatch, skin, in shopRect, UiButtonKind.Secondary, UiButton.Resolve(in shopRect, mouseScreenPos, pointerDown));

        for (int t = 0; t < 2; t++)
        {
            RectangleF tabRect = ClassSkillsLayout.GetTabRect(in layout, t);
            bool activeTab = t == 1 == _showPassives;
            bool tabHover = mouseScreenPos.HasValue && tabRect.Contains(mouseScreenPos.Value);
            UiSurface.DrawSlot(spriteBatch, skin, in tabRect, empty: false, tabHover, activeTab ? UiPalette.Ember : default);
        }

        ProgressionConfig? cfg = world.Progression?.Current;
        bool isTrainingAny = world.LocalTrainingSkillId != 0;
        float s = layout.Scale;
        float iconSize = MathF.Round(38f * s);
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            bool isThisTraining = world.LocalTrainingSkillId == skill.Id;
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);

            UiSurface.DrawSlot(spriteBatch, skin, in cardRect, empty: false, hover: false, isThisTraining ? UiPalette.Ember : default);

            RectangleF iconSocket = new(cardRect.X + MathF.Round(8f * s), cardRect.Y + MathF.Round(12f * s), iconSize, iconSize);
            UiSurface.DrawSlot(spriteBatch, skin, in iconSocket, empty: rank == 0, hover: false);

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
        ProgressionConfig? cfg = world.Progression?.Current;

        float s = layout.Scale;
        float iconSize = MathF.Round(38f * s);
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);
            RectangleF iconSocket = new(cardRect.X + MathF.Round(8f * s), cardRect.Y + MathF.Round(12f * s), iconSize, iconSize);
            Vector2 center = new(iconSocket.X + (iconSocket.Width * 0.5f), iconSocket.Y + (iconSocket.Height * 0.5f));
            SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, center, SkillGlyphRenderer.ResolveAccentColor(skill), rank > 0, tier);
            if (cfg is not null && LacksRequirement(world, cfg, skill, rank))
            {
                float mark = MathF.Round(11f * s);
                UiGlyphs.DrawLacking(batch, new RectangleF(cardRect.X + MathF.Round(52f * s), cardRect.Y + MathF.Round(46f * s), mark, mark));
            }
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
        string statusText = _statusHeader.Format(
            "skill_master.wallet",
            new TextArg("power", PowerNumberFormatter.FormatCompact(world.LocalPlayerPower)),
            new TextArg("tn", PowerNumberFormatter.FormatCompact(world.LocalPlayerPotential)),
            new TextArg("diamonds", this.Diamonds(world.LocalPlayerDiamonds)));
        float statusLeft = shopRect.X - MathF.Round(4f * s) - StatusWidth(in layout);
        float statusWidth = uiFont.MeasureString(statusText, scale: UiMetrics.BodyScale).Width;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            statusText,
            new Vector2(MathF.Max(statusLeft, shopRect.X - MathF.Round(12f * s) - statusWidth), layout.Oy + MathF.Round(13f * s)),
            StatusWidth(in layout),
            world.LocalPlayerPotential > 0UL ? UiPalette.TextWarm : UiPalette.TextMuted,
            black,
            UiMetrics.BodyScale);
        UiButton.DrawLabel(spriteBatch, uiFont, GameText.Get("skill_master.shop_btn"), in shopRect, UiButtonState.Normal);

        for (int t = 0; t < 2; t++)
        {
            RectangleF tabRect = ClassSkillsLayout.GetTabRect(in layout, t);
            bool activeTab = t == 1 == _showPassives;
            string tabTxt = GameText.Get(t == 0 ? "hud.skills.tab_active" : "hud.skills.tab_passive");
            NineSliceUiSkin.DrawCenteredText(spriteBatch, uiFont, tabTxt, in tabRect, activeTab ? UiPalette.TextPrimary : UiPalette.TextMuted, black, UiMetrics.BodyScale);
        }

        ProgressionConfig? cfg = world.Progression?.Current;
        bool isTrainingAny = world.LocalTrainingSkillId != 0;
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);
            RectangleF btnRect = ClassSkillsLayout.GetTrainButtonRect(in layout, i);
            float textX = cardRect.X + MathF.Round(52f * s);
            float fullW = cardRect.Right - textX - MathF.Round(6f * s);

            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                uiFont,
                _rankLines[i].Format(
                    "hud.skills.rank_line",
                    new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
                    new TextArg("rank", rank),
                    new TextArg("max", skill.MaxRank)),
                new Vector2(textX, cardRect.Y + MathF.Round(5f * s)),
                fullW,
                rank > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary,
                black,
                UiMetrics.BodyScale);

            string summary = _details[i].Format("skill_master.summary_line", new TextArg("summary", _skillSummaries.Text(skill.Code, skill.Summary)));
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                uiFont,
                summary,
                new Vector2(textX, cardRect.Y + MathF.Round(24f * s)),
                fullW,
                UiPalette.TextMuted,
                black,
                UiMetrics.CaptionScale);

            string btnLabel;
            bool actionable = false;
            if (world.LocalTrainingSkillId == skill.Id)
            {
                int remSec = (int)Math.Max(0L, (world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 999L) / 1000L);
                btnLabel = PowerNumberFormatter.FormatDuration(remSec);
            }
            else if (rank >= skill.MaxRank)
            {
                btnLabel = GameText.Get("hud.skills.max");
            }
            else if (cfg is not null && cfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong reqPower, out ulong tnCost, out int durSec, out _, out _))
            {
                string reqLine = _costLines[i].Format(
                    "skill_master.req_line",
                    new TextArg("power", PowerNumberFormatter.FormatCompact(reqPower)),
                    new TextArg("tn", PowerNumberFormatter.FormatCompact(tnCost)),
                    new TextArg("time", PowerNumberFormatter.FormatDuration(durSec)));
                bool lacks = LacksRequirement(world, cfg, skill, rank);
                float reqX = textX + (lacks ? MathF.Round(14f * s) : 0f);
                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    uiFont,
                    reqLine,
                    new Vector2(reqX, cardRect.Y + MathF.Round(45f * s)),
                    btnRect.X - reqX - MathF.Round(4f * s),
                    lacks ? UiPalette.DangerText : UiPalette.TextPrimary,
                    black,
                    UiMetrics.CaptionScale);

                actionable = !isTrainingAny && !lacks;
                btnLabel = GameText.Get("skill_master.train_btn");
            }
            else
            {
                btnLabel = GameText.Get("skill_master.train_btn");
            }

            UiButton.DrawLabel(spriteBatch, uiFont, btnLabel, in btnRect, actionable ? UiButtonState.Normal : UiButtonState.Disabled, UiMetrics.CaptionScale);
        }

        if (isTrainingAny && world.Skills.Current.TryGet(world.LocalTrainingSkillId, out SkillDefinition? trDef))
        {
            RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
            long remMs = Math.Max(0L, world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            int remSec = (int)((remMs + 999L) / 1000L);
            int diamonds = SkipCost(world);
            string banner = _bannerText.Format(
                "skill_master.training_banner",
                new TextArg("name", _skillNames.Text(trDef.Code, trDef.DisplayName)),
                new TextArg("rank", world.LocalTrainingTargetRank),
                new TextArg("time", PowerNumberFormatter.FormatDuration(remSec)));
            RectangleF skipRect = GetSkipButtonRect(in layout);
            float bannerW = skipRect.X - strip.X - MathF.Round(18f * s);
            TextLayoutOptions wrap = new(bannerW, wordWrap: true);
            _ = SkillTooltipBuilder.DrawWrappedLine(
                spriteBatch,
                uiFont,
                banner,
                strip.X + MathF.Round(10f * s),
                strip.Y + MathF.Round(14f * s),
                bannerW,
                in wrap,
                UiMetrics.BodyScale,
                UiPalette.TextWarm,
                black,
                0f);

            string skipText = _skipBtnText.Format("skill_master.skip_btn", new TextArg("diamonds", diamonds.ToString(CultureInfo.InvariantCulture)));
            UiButton.DrawLabel(spriteBatch, uiFont, skipText, in skipRect, CanPaySkip(world) ? UiButtonState.Normal : UiButtonState.Disabled);
            RectangleF cancelRect = GetCancelButtonRect(in layout);
            UiButton.DrawLabel(spriteBatch, uiFont, GameText.Get("skill_master.cancel_btn"), in cancelRect, UiButtonState.Normal);
        }
    }

    private void PopulateTabSkills(IWorldReadModel world)
    {
        _skills.Clear();
        _ = PlayerModalTabs.HasClassSkills(world, _allSkills);
        foreach (SkillDefinition skill in _allSkills)
        {
            if (skill.IsPassive == _showPassives)
            {
                _skills.Add(skill);
            }
        }
    }

    internal static RectangleF GetCloseRect(in PlayerModalLayout layout) =>
        UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale);

    // Formatted when the balance changes, not on every frame.
    private string Diamonds(long diamonds)
    {
        if (diamonds != _diamonds)
        {
            _diamonds = diamonds;
            _diamondsText = PowerNumberFormatter.FormatCompact((ulong)Math.Max(0L, diamonds));
        }

        return _diamondsText;
    }

    /// <summary>Width of the balances line, between the window's title and the shop button.</summary>
    internal static float StatusWidth(in PlayerModalLayout layout) =>
        GetShopButtonRect(in layout).X - layout.ContentX - MathF.Round(212f * layout.Scale);

    internal static RectangleF GetShopButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF close = GetCloseRect(in layout);
        float w = MathF.Round(132f * s);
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
