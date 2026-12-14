// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Dark-fantasy 8-tier repeatable mystery bounty board modal (ADR-077): hides monster targets until accepted,
/// enforces 10 daily turns &amp; 1 active quest at a time, and frames Gold / Diamond / Lucky Spin Ticket reward pools.
/// </summary>
internal sealed class BountyBoardModalWidget
{
    private readonly CachedText _header = new();
    private readonly CachedText _turnsLeft = new();
    private readonly CachedText _activeLimit = new();
    private readonly CachedText _exhaustedBanner = new();
    private readonly CachedText[] _objectives = CreateCachedTextArray(BountyBoardLayout.MaxSlots);
    private readonly ObjectiveKey[] _objectiveKeys = new ObjectiveKey[BountyBoardLayout.MaxSlots];
    private readonly string[] _objectiveLines = CreateEmptyStringArray(BountyBoardLayout.MaxSlots);
    private readonly CachedText[] _goldText = CreateCachedTextArray(BountyBoardLayout.MaxSlots);
    private readonly CachedText[] _diaText = CreateCachedTextArray(BountyBoardLayout.MaxSlots);
    private readonly CachedText[] _ticketText = CreateCachedTextArray(BountyBoardLayout.MaxSlots);
    private readonly CachedText _acceptLabel = new();
    private readonly CachedText _lockedLabel = new();
    private readonly CachedText _noTurnsLabel = new();
    private readonly CachedText _claimLabel = new();
    private readonly CachedText _deliverLabel = new();
    private readonly CachedText _abandonLabel = new();
    private readonly CachedText _claimedLabel = new();

    private readonly record struct ObjectiveKey(
        int LangVersion,
        int ItemCount,
        int MonsterCount,
        BountyObjectiveKind ObjectiveKind,
        BountySlotState State,
        ushort TargetId,
        ushort CurrentCount,
        ushort RequiredCount);

    /// <summary>Draws the bounty board modal without drawing its own scrim (handled by <see cref="HudModalDispatcher"/>).</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(world);

        (float ox, float oy) = BountyBoardLayout.Origin(viewportWidth, viewportHeight);
        BountyBoardView board = world.BountyBoard;
        IReadOnlyList<BountyContractView> contracts = board.Contracts;
        int count = Math.Min(contracts.Count, BountyBoardLayout.MaxSlots);
        bool hasActive = board.HasActiveContract;
        bool hasReady = board.HasReadyToClaim;
        int remainingTurns = board.RemainingDailyTurns;
        int maxTurns = board.EffectiveMaxTurns;
        bool noTurnsLeft = remainingTurns <= 0;

        // Pass 1: Skins (outer window, close button, header badges, rule banner, 8 cards, action buttons)
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawWindow(spriteBatch, BountyBoardLayout.PanelRect(ox, oy), UiPalette.BorderOuter, bodyAlpha: 248);

        RectangleF close = BountyBoardLayout.CloseRect(ox, oy);
        bool hoverClose = mouse.HasValue && close.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, in close, hoverClose ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        RectangleF turnsBadge = BountyBoardLayout.TurnsBadgeRect(ox, oy);
        skin.DrawCard(spriteBatch, in turnsBadge, noTurnsLeft ? UiPalette.DangerBorder : UiPalette.BorderActive, bodyAlpha: 225);

        RectangleF activeBadge = BountyBoardLayout.ActiveBadgeRect(ox, oy);
        skin.DrawCard(spriteBatch, in activeBadge, hasActive ? UiPalette.BorderActive : UiPalette.BorderSubtle, bodyAlpha: 225);

        RectangleF banner = BountyBoardLayout.BannerRect(ox, oy);
        ColorRgba bannerBorder = hasReady
            ? UiPalette.ConfirmBorder
            : hasActive
                ? UiPalette.BorderActive
                : noTurnsLeft
                    ? UiPalette.DangerBorder
                    : UiPalette.BorderSubtle;
        skin.DrawCard(spriteBatch, in banner, bannerBorder, bodyAlpha: 225);

        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            bool dimmed = (c.State == BountySlotState.Available && !hasActive && noTurnsLeft) || c.State == BountySlotState.Claimed;
            ColorRgba cardBorder = c.IsReadyToClaim
                ? UiPalette.ConfirmBorder
                : c.State == BountySlotState.Accepted
                    ? style.Accent
                    : dimmed
                        ? UiPalette.BorderSubtle
                        : style.Rim;
            skin.DrawCard(spriteBatch, in card, cardBorder, bodyAlpha: dimmed ? (byte)195 : (byte)238);

            RectangleF action = BountyBoardLayout.ActionRect(card);
            bool hoverAction = mouse.HasValue && action.Contains(mouse.Value);
            (ColorRgba btnFill, ColorRgba btnBorder) = ResolveButtonStyle(c, hasActive, noTurnsLeft, hoverAction);
            skin.DrawButton(spriteBatch, in action, btnFill, btnBorder);
        }

        spriteBatch.End();

        // Pass 2: Procedural vector crests, mystery reward frames, coin/diamond/ticket icons, progress bars, close X
        geometryBatch.Begin(screenProj);
        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            bool dimmed = (c.State == BountySlotState.Available && !hasActive && noTurnsLeft) || c.State == BountySlotState.Claimed;

            ColorRgba stripeCol = c.IsReadyToClaim ? UiPalette.ConfirmBorder : dimmed ? UiPalette.BorderSubtle : style.Accent;
            geometryBatch.FillRectangle(new RectangleF(card.X + 3f, card.Y + 7f, 3f, card.Height - 14f), stripeCol);

            BountyTierPalette.DrawCrest(geometryBatch, BountyBoardLayout.CrestRect(card), c.Tier, dimmed);

            if (c.State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                RectangleF bar = BountyBoardLayout.ProgressBarRect(card);
                float ratio = c.RequiredCount > 0 ? Math.Clamp((float)c.CurrentCount / c.RequiredCount, 0f, 1f) : 0f;
                BountyTierPalette.DrawProgressBar(geometryBatch, in bar, ratio, c.IsReadyToClaim ? UiPalette.ConfirmBorder : style.Accent);
            }

            RectangleF rewardBox = BountyBoardLayout.GoldFrameRect(card);
            ColorRgba boxFill = dimmed ? new ColorRgba(14, 15, 18, 200) : new ColorRgba(24, 20, 12, 236);
            ColorRgba boxRim = dimmed ? UiPalette.BorderSubtle : new ColorRgba(196, 152, 62, 215);
            geometryBatch.FillRectangle(rewardBox, boxFill);
            geometryBatch.DrawRectangle(rewardBox, boxRim, 1.2f);

            float iconY = rewardBox.Y + (rewardBox.Height * 0.5f);
            BountyTierPalette.DrawGoldCoin(geometryBatch, new Vector2(rewardBox.X + 11f, iconY), 4.5f, dimmed);

            ColorRgba diamondCol = dimmed ? new ColorRgba(90, 110, 120, 180) : new ColorRgba(96, 210, 252, 255);
            BountyTierPalette.DrawDiamondPip(geometryBatch, new Vector2(rewardBox.X + 104f, iconY), 4f, diamondCol);

            BountyTierPalette.DrawTicketIcon(geometryBatch, new Vector2(rewardBox.X + 168f, iconY), dimmed);
        }

        UiGlyphs.DrawClose(geometryBatch, in close, UiPalette.TextPrimary);
        geometryBatch.End();

        // Pass 3: Crisp text labels, sealed descriptions, reward pool bounds, and action buttons
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        string header = _header.Format("bounty.title", new TextArg("day", board.DayNumber));
        spriteBatch.DrawOutlinedString(font, header, new Vector2(ox + BountyBoardLayout.Pad, oy + 12f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1.0f);

        string turnsText = _turnsLeft.Format("bounty.turns_left", new TextArg("left", remainingTurns), new TextArg("max", maxTurns));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, turnsText, in turnsBadge, noTurnsLeft ? UiPalette.DangerBorder : UiPalette.TextWarm, UiPalette.TextOutline, 0.80f);

        string activeText = _activeLimit.Format("bounty.active_limit", new TextArg("count", hasActive ? 1 : 0));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, activeText, in activeBadge, hasActive ? UiPalette.TextWarm : UiPalette.TextMuted, UiPalette.TextOutline, 0.80f);

        string ruleText = hasReady
            ? GameText.Get("bounty.rule_ready")
            : hasActive
                ? GameText.Get("bounty.rule_busy")
                : noTurnsLeft
                    ? _exhaustedBanner.Format("bounty.rule_exhausted", new TextArg("max", maxTurns))
                    : GameText.Get("bounty.rule_idle");
        ColorRgba ruleColor = hasReady
            ? UiPalette.ConfirmBorder
            : hasActive
                ? UiPalette.TextWarm
                : noTurnsLeft
                    ? UiPalette.DangerBorder
                    : UiPalette.TextMuted;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, ruleText, in banner, ruleColor, UiPalette.TextOutline, 0.80f);

        int langVersion = GameText.Current.Version;
        int itemCount = world.Items.Rules.ItemCatalog.Count;
        int monsterCount = world.MonsterIds.Count;

        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            BountyTierSpec spec = c.TierSpec;
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            bool dimmed = (c.State == BountySlotState.Available && !hasActive && noTurnsLeft) || c.State == BountySlotState.Claimed;

            string tierName = BountyTextFormatter.GetTierName(c.Tier);
            spriteBatch.DrawOutlinedString(font, tierName, new Vector2(card.X + 66f, card.Y + 8f), dimmed ? UiPalette.TextMuted : style.Accent, UiPalette.TextOutline, 1, 0.90f);

            if (c.State == BountySlotState.Completed)
            {
                spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.status.ready"), new Vector2(card.X + 206f, card.Y + 9f), UiPalette.ConfirmBorder, UiPalette.TextOutline, 1, 0.78f);
            }
            else if (c.State == BountySlotState.Accepted)
            {
                spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.status.active"), new Vector2(card.X + 206f, card.Y + 9f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 0.78f);
            }

            if (c.State == BountySlotState.Available)
            {
                string descKey = !hasActive && noTurnsLeft ? "bounty.exhausted_desc" : "bounty.sealed_desc";
                spriteBatch.DrawOutlinedString(font, GameText.Get(descKey), new Vector2(card.X + 66f, card.Y + 29f), UiPalette.TextMuted, UiPalette.TextOutline, 1, 0.80f);
            }
            else
            {
                ObjectiveKey key = new(langVersion, itemCount, monsterCount, c.ObjectiveKind, c.State, c.TargetId, c.CurrentCount, c.RequiredCount);
                if (_objectiveKeys[i] != key)
                {
                    _objectiveKeys[i] = key;
                    _objectiveLines[i] = BountyTextFormatter.FormatObjective(_objectives[i], world, in c);
                }

                ColorRgba objCol = c.IsReadyToClaim ? UiPalette.ConfirmBorder : UiPalette.TextPrimary;
                spriteBatch.DrawOutlinedString(font, _objectiveLines[i], new Vector2(card.X + 66f, card.Y + 28f), objCol, UiPalette.TextOutline, 1, 0.82f);
            }

            RectangleF rewardBox = BountyBoardLayout.GoldFrameRect(card);
            string goldLine = _goldText[i].Format(
                "bounty.reward_range",
                new TextArg("min", PowerNumberFormatter.FormatCompact((ulong)spec.MinGold)),
                new TextArg("max", PowerNumberFormatter.FormatCompact((ulong)spec.MaxGold)));
            ColorRgba goldCol = dimmed ? UiPalette.TextMuted : new ColorRgba(248, 210, 104, 255);
            spriteBatch.DrawOutlinedString(font, goldLine, new Vector2(rewardBox.X + 19f, rewardBox.Y + 4f), goldCol, UiPalette.TextOutline, 1, 0.75f);

            string diaLine = _diaText[i].Format(
                "bounty.reward_range",
                new TextArg("min", spec.MinDiamonds),
                new TextArg("max", spec.MaxDiamonds));
            ColorRgba diaCol = dimmed ? UiPalette.TextMuted : new ColorRgba(154, 232, 255, 255);
            spriteBatch.DrawOutlinedString(font, diaLine, new Vector2(rewardBox.X + 112f, rewardBox.Y + 4f), diaCol, UiPalette.TextOutline, 1, 0.75f);

            string ticketLine = _ticketText[i].Format(
                "bounty.reward_ticket",
                new TextArg("count", spec.MaxTickets));
            ColorRgba ticketCol = dimmed ? UiPalette.TextMuted : new ColorRgba(253, 224, 71, 255);
            spriteBatch.DrawOutlinedString(font, ticketLine, new Vector2(rewardBox.X + 178f, rewardBox.Y + 4f), ticketCol, UiPalette.TextOutline, 1, 0.75f);

            RectangleF action = BountyBoardLayout.ActionRect(card);
            (string btnText, ColorRgba btnTextCol) = this.ResolveButtonLabel(c, hasActive, noTurnsLeft);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, btnText, in action, btnTextCol, UiPalette.TextOutline, 0.82f);
        }

        spriteBatch.End();
    }

    private static (ColorRgba Fill, ColorRgba Border) ResolveButtonStyle(BountyContractView c, bool hasActive, bool noTurnsLeft, bool hover) => c.State switch
    {
        BountySlotState.Available when !hasActive && !noTurnsLeft => (hover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder),
        BountySlotState.Available => (UiPalette.SlotFill, UiPalette.BorderSubtle),
        BountySlotState.Completed => (hover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder),
        BountySlotState.Accepted when c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial =>
            (hover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder),
        BountySlotState.Accepted => (hover ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder),
        BountySlotState.Claimed or _ => (UiPalette.SlotFill, UiPalette.BorderSubtle),
    };

    private (string Label, ColorRgba Color) ResolveButtonLabel(BountyContractView c, bool hasActive, bool noTurnsLeft) => c.State switch
    {
        BountySlotState.Available when hasActive => (_lockedLabel.Format("bounty.locked"), UiPalette.TextMuted),
        BountySlotState.Available when noTurnsLeft => (_noTurnsLabel.Format("bounty.no_turns"), UiPalette.TextMuted),
        BountySlotState.Available => (_acceptLabel.Format("bounty.accept"), UiPalette.TextWarm),
        BountySlotState.Completed => (_claimLabel.Format("bounty.claim"), UiPalette.TextWarm),
        BountySlotState.Accepted when c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial =>
            (_deliverLabel.Format("bounty.deliver"), UiPalette.TextWarm),
        BountySlotState.Accepted => (_abandonLabel.Format("bounty.abandon"), UiPalette.TextPrimary),
        BountySlotState.Claimed or _ => (_claimedLabel.Format("bounty.claimed"), UiPalette.TextMuted),
    };

    private static CachedText[] CreateCachedTextArray(int count)
    {
        CachedText[] arr = new CachedText[count];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new CachedText();
        }

        return arr;
    }

    private static string[] CreateEmptyStringArray(int count)
    {
        string[] arr = new string[count];
        Array.Fill(arr, string.Empty);
        return arr;
    }
}
