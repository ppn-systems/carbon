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
    private readonly CachedText[] _rankLines = CreateCachedTextArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText[] _details = CreateCachedTextArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText[] _costLines = CreateCachedTextArray(ClassSkillsLayout.MaxRenderedCards);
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
            if (!ClassSkillsLayout.GetUpgradeButtonRect(in layout, i).Contains(mousePos))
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
        Vector2? mouseScreenPos)
    {
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos);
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
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        PlayerModalTabs.DrawWindowChromeSkin(spriteBatch, skin, in layout);
        this.PopulateTabSkills(world);

        // Close [X] & Tome Shop button
        RectangleF closeRect = GetCloseRect(in layout);
        bool hoverClose = mouseScreenPos.HasValue && closeRect.Contains(mouseScreenPos.Value);
        skin.DrawButton(spriteBatch, in closeRect, hoverClose ? new ColorRgba(158, 46, 52, 245) : UiPalette.SlotFill, UiPalette.BorderOuter);

        RectangleF shopRect = GetShopButtonRect(in layout);
        bool hoverShop = mouseScreenPos.HasValue && shopRect.Contains(mouseScreenPos.Value);
        skin.DrawButton(spriteBatch, in shopRect, hoverShop ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder);

        for (int t = 0; t < 2; t++)
        {
            RectangleF tabRect = ClassSkillsLayout.GetTabRect(in layout, t);
            bool isPassiveTab = t == 1;
            bool activeTab = isPassiveTab == _showPassives;
            bool tabHover = mouseScreenPos.HasValue && tabRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in tabRect,
                activeTab ? UiPalette.ConfirmFill : (tabHover ? UiPalette.CardFill : UiPalette.SlotFill),
                activeTab ? UiPalette.BorderActive : UiPalette.BorderSubtle);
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

            skin.DrawInset(spriteBatch, in cardRect, UiPalette.SlotFill, isThisTraining ? UiPalette.ConfirmBorder : (rank > 0 ? UiPalette.BorderActive : UiPalette.BorderSubtle));

            RectangleF iconSocket = new(cardRect.X + MathF.Round(8f * s), cardRect.Y + MathF.Round(12f * s), iconSize, iconSize);
            skin.DrawSlot(spriteBatch, in iconSocket, UiPalette.WindowFill, UiPalette.BorderOuter);

            bool canTrain = false;
            if (!isTrainingAny && rank < skill.MaxRank && cfg is not null &&
                cfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong reqPower, out ulong tnCost, out _, out _, out _))
            {
                canTrain = world.IsLocalPlayerCreative || (world.LocalPlayerPower >= reqPower && world.LocalPlayerPotential >= tnCost);
            }

            RectangleF btnRect = ClassSkillsLayout.GetUpgradeButtonRect(in layout, i);
            bool hoverBtn = canTrain && mouseScreenPos.HasValue && btnRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in btnRect,
                canTrain ? (hoverBtn ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill) : UiPalette.SlotFill,
                canTrain ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }

        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        skin.DrawInset(spriteBatch, in strip, UiPalette.WindowFill, UiPalette.BorderOuter);
        if (isTrainingAny)
        {
            RectangleF skipRect = GetSkipButtonRect(in layout);
            bool hoverSkip = mouseScreenPos.HasValue && skipRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(spriteBatch, in skipRect, hoverSkip ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder);

            RectangleF cancelRect = GetCancelButtonRect(in layout);
            bool hoverCancel = mouseScreenPos.HasValue && cancelRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(spriteBatch, in cancelRect, hoverCancel ? UiPalette.SlotHoverFill : UiPalette.SlotFill, UiPalette.DangerBorder);
        }
    }

    private void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        UiGlyphs.DrawClose(batch, GetCloseRect(in layout), UiPalette.TextPrimary);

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
        float ts = layout.TextScale;
        ColorRgba black = UiPalette.TextOutline;

        RectangleF shopRect = GetShopButtonRect(in layout);
        RectangleF closeRect = GetCloseRect(in layout);
        float reserved = layout.Ox + layout.PanelW - shopRect.X + MathF.Round(8f * s);
        string statusText = _statusHeader.Format(
            "skill_master.wallet",
            new TextArg("power", PowerNumberFormatter.FormatCompact(world.LocalPlayerPower)),
            new TextArg("tn", PowerNumberFormatter.FormatCompact(world.LocalPlayerPotential)));
        PlayerModalTabs.DrawWindowChromeText(
            spriteBatch,
            uiFont,
            in layout,
            GameText.Get("skill_master.title"),
            statusText,
            world.LocalPlayerPotential > 0UL,
            rightReservedWidth: reserved);

        NineSliceUiSkin.DrawCenteredText(spriteBatch, uiFont, GameText.Get("skill_master.shop_btn"), in shopRect, UiPalette.TextPrimary, black, 0.80f * ts);
        _ = closeRect;

        for (int t = 0; t < 2; t++)
        {
            RectangleF tabRect = ClassSkillsLayout.GetTabRect(in layout, t);
            bool isPassiveTab = t == 1;
            bool activeTab = isPassiveTab == _showPassives;
            string tabTxt = GameText.Get(t == 0 ? "hud.skills.tab_active" : "hud.skills.tab_passive");
            NineSliceUiSkin.DrawCenteredText(spriteBatch, uiFont, tabTxt, in tabRect, activeTab ? UiPalette.TextPrimary : UiPalette.TextMuted, black, 0.80f * ts);
        }

        ProgressionConfig? cfg = world.Progression?.Current;
        bool isTrainingAny = world.LocalTrainingSkillId != 0;
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);
            RectangleF btnRect = ClassSkillsLayout.GetUpgradeButtonRect(in layout, i);
            float textX = cardRect.X + MathF.Round(52f * s);
            float maxTitleW = cardRect.Right - textX - MathF.Round(8f * s);

            spriteBatch.DrawOutlinedString(
                uiFont,
                NineSliceUiSkin.TruncateToWidth(
                    uiFont,
                    _rankLines[i].Format(
                        "hud.skills.rank_line",
                        new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
                        new TextArg("rank", rank),
                        new TextArg("max", skill.MaxRank)),
                    maxTitleW,
                    0.86f * ts),
                new Vector2(textX, cardRect.Y + MathF.Round(6f * s)),
                rank > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary,
                black,
                1,
                0.86f * ts);

            float maxDetailW = btnRect.X - textX - MathF.Round(8f * s);
            string summary = _details[i].Format("skill_master.summary_line", new TextArg("summary", _skillSummaries.Text(skill.Code, skill.Summary)));
            spriteBatch.DrawOutlinedString(
                uiFont,
                NineSliceUiSkin.TruncateToWidth(uiFont, summary, maxDetailW, 0.74f * ts),
                new Vector2(textX, cardRect.Y + MathF.Round(24f * s)),
                UiPalette.TextMuted,
                black,
                1,
                0.74f * ts);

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
                spriteBatch.DrawOutlinedString(
                    uiFont,
                    NineSliceUiSkin.TruncateToWidth(uiFont, reqLine, maxDetailW, 0.70f * ts),
                    new Vector2(textX, cardRect.Y + MathF.Round(41f * s)),
                    world.LocalPlayerPower >= reqPower && world.LocalPlayerPotential >= tnCost ? UiPalette.TextPrimary : UiPalette.DangerBorder,
                    black,
                    1,
                    0.70f * ts);

                actionable = !isTrainingAny && (world.IsLocalPlayerCreative || (world.LocalPlayerPower >= reqPower && world.LocalPlayerPotential >= tnCost));
                btnLabel = GameText.Get("skill_master.train_btn");
            }
            else
            {
                btnLabel = GameText.Get("skill_master.train_btn");
            }

            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                uiFont,
                NineSliceUiSkin.TruncateToWidth(uiFont, btnLabel, btnRect.Width - MathF.Round(6f * s), 0.76f * ts),
                in btnRect,
                actionable ? UiPalette.TextPrimary : UiPalette.TextMuted,
                black,
                0.76f * ts);
        }

        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        if (isTrainingAny && world.Skills.Current.TryGet(world.LocalTrainingSkillId, out SkillDefinition? trDef))
        {
            long remMs = Math.Max(0L, world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            int remSec = (int)((remMs + 999L) / 1000L);
            int diamonds = cfg?.SkillTraining.ComputeRemainingSkipDiamonds(world.LocalTrainingTargetRank, trDef.TrainingTier, remMs) ?? 0;
            string banner = _bannerText.Format(
                "skill_master.training_banner",
                new TextArg("name", _skillNames.Text(trDef.Code, trDef.DisplayName)),
                new TextArg("rank", world.LocalTrainingTargetRank),
                new TextArg("time", PowerNumberFormatter.FormatDuration(remSec)));
            RectangleF skipRect = GetSkipButtonRect(in layout);
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                uiFont,
                banner,
                new Vector2(strip.X + MathF.Round(10f * s), strip.Y + MathF.Round(14f * s)),
                skipRect.X - strip.X - MathF.Round(18f * s),
                UiPalette.TextWarm,
                black,
                0.84f * ts);

            string skipText = _skipBtnText.Format("skill_master.skip_btn", new TextArg("diamonds", diamonds.ToString(CultureInfo.InvariantCulture)));
            NineSliceUiSkin.DrawCenteredText(spriteBatch, uiFont, skipText, skipRect, UiPalette.TextPrimary, black, 0.80f * ts);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, uiFont, GameText.Get("skill_master.cancel_btn"), GetCancelButtonRect(in layout), UiPalette.TextPrimary, black, 0.80f * ts);
        }
        else
        {
            string hint = GameText.Get("skill_master.idle_hint");
            NineSliceUiSkin.DrawCenteredText(spriteBatch, uiFont, hint, in strip, UiPalette.TextMuted, black, 0.82f * ts);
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

    internal static RectangleF GetCloseRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float size = MathF.Round(22f * s);
        return new RectangleF(layout.Ox + layout.PanelW - size - MathF.Round(10f * s), layout.Oy + MathF.Round(8f * s), size, size);
    }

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

    private static CachedText[] CreateCachedTextArray(int count)
    {
        CachedText[] arr = new CachedText[count];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new CachedText();
        }

        return arr;
    }
}
