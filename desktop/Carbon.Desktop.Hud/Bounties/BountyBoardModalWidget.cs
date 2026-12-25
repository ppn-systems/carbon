// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Hud.Codex;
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
    private readonly CachedText[] _objectives = CachedText.CreateArray(BountyBoardLayout.MaxSlots);
    private readonly ObjectiveKey[] _objectiveKeys = new ObjectiveKey[BountyBoardLayout.MaxSlots];
    private readonly string[] _objectiveLines = CreateEmptyStringArray(BountyBoardLayout.MaxSlots);
    private readonly CachedText[] _goldText = CachedText.CreateArray(BountyBoardLayout.MaxSlots);
    private readonly CachedText[] _diaText = CachedText.CreateArray(BountyBoardLayout.MaxSlots);
    private readonly CachedText[] _ticketText = CachedText.CreateArray(BountyBoardLayout.MaxSlots);
    private readonly CachedText _acceptLabel = new();
    private readonly CachedText _lockedLabel = new();
    private readonly CachedText _noTurnsLabel = new();
    private readonly CachedText _claimLabel = new();
    private readonly CachedText _deliverLabel = new();
    private readonly CachedText _abandonLabel = new();
    private readonly CachedText _abandonAskLabel = new();
    private readonly BountyExpiryText _expiry = new();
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

    /// <summary>Draws the bounty board modal without drawing its own scrim (handled by the window).</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown = false)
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

        // Pass 1: Skins (frame, header badges, rule banner, 8 cards, action buttons)
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        RectangleF panel = BountyBoardLayout.PanelRect(ox, oy);
        RectangleF close = BountyBoardLayout.CloseRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, mouse, pointerDown));

        RectangleF turnsBadge = BountyBoardLayout.TurnsBadgeRect(ox, oy);
        UiSurface.DrawCard(spriteBatch, skin, in turnsBadge);
        RectangleF activeBadge = BountyBoardLayout.ActiveBadgeRect(ox, oy);
        UiSurface.DrawCard(spriteBatch, skin, in activeBadge);
        RectangleF banner = BountyBoardLayout.BannerRect(ox, oy);
        UiSurface.DrawCard(spriteBatch, skin, in banner);

        for (int i = 0; i < count; i++)
        {
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            UiSurface.DrawCard(spriteBatch, skin, in card);

            RectangleF action = BountyBoardLayout.ActionRect(card);
            (UiButtonKind kind, bool enabled) = ResolveButton(contracts[i], hasActive, noTurnsLeft);
            UiButton.Draw(spriteBatch, skin, in action, kind, UiButton.Resolve(in action, mouse, pointerDown, enabled));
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

            ColorRgba stripeCol = c.IsReadyToClaim ? UiPalette.SuccessText : dimmed ? UiPalette.BorderSubtle : style.Accent;
            geometryBatch.FillRectangle(new RectangleF(card.X + 3f, card.Y + 7f, 3f, card.Height - 14f), stripeCol);

            BountyTierPalette.DrawCrest(geometryBatch, BountyBoardLayout.CrestRect(card), c.Tier, dimmed);

            if (c.State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                RectangleF bar = BountyBoardLayout.ProgressBarRect(card);
                float ratio = c.RequiredCount > 0 ? Math.Clamp((float)c.CurrentCount / c.RequiredCount, 0f, 1f) : 0f;
                BountyTierPalette.DrawProgressBar(geometryBatch, in bar, ratio, c.IsReadyToClaim ? UiPalette.ConfirmBorder : style.Accent);
            }

            RectangleF rewardBox = BountyBoardLayout.GoldFrameRect(card);
            geometryBatch.FillRectangle(rewardBox, UiPalette.GlassCell);

            float iconY = rewardBox.Y + (rewardBox.Height * 0.5f);
            BountyTierPalette.DrawGoldCoin(geometryBatch, new Vector2(rewardBox.X + 11f, iconY), 4.5f, dimmed);

            ColorRgba diamondCol = dimmed ? new ColorRgba(90, 110, 120, 180) : new ColorRgba(96, 210, 252, 255);
            BountyTierPalette.DrawDiamondPip(geometryBatch, new Vector2(rewardBox.X + 104f, iconY), 4f, diamondCol);

            BountyTierPalette.DrawTicketIcon(geometryBatch, new Vector2(rewardBox.X + 168f, iconY), dimmed);
        }

        UiWindowFrame.DrawCloseGlyph(geometryBatch, in panel);
        geometryBatch.End();

        // Pass 3: Crisp text labels, sealed descriptions, reward pool bounds, and action buttons
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        string header = _header.Format("bounty.title", new TextArg("day", board.DayNumber));
        UiWindowFrame.DrawTitle(spriteBatch, font, header, ox + BountyBoardLayout.Pad, oy, turnsBadge.X - (ox + BountyBoardLayout.Pad) - UiMetrics.Space2);

        string turnsText = _turnsLeft.Format("bounty.turns_left", new TextArg("left", remainingTurns), new TextArg("max", maxTurns));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, turnsText, in turnsBadge, noTurnsLeft ? UiPalette.DangerText : UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.CaptionScale);

        string activeText = _activeLimit.Format("bounty.active_limit", new TextArg("count", hasActive ? 1 : 0));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, activeText, in activeBadge, hasActive ? UiPalette.TextWarm : UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);

        bool asking = board.PendingAbandonSlot is not null;
        string ruleText = asking
            ? GameText.Get("bounty.rule_abandon")
            : hasReady
            ? GameText.Get("bounty.rule_ready")
            : hasActive
                ? GameText.Get("bounty.rule_busy")
                : noTurnsLeft
                    ? _exhaustedBanner.Format("bounty.rule_exhausted", new TextArg("max", maxTurns))
                    : GameText.Get("bounty.rule_idle");
        ColorRgba ruleColor = asking
            ? UiPalette.DangerText
            : hasReady
            ? UiPalette.ConfirmBorder
            : hasActive
                ? UiPalette.TextWarm
                : noTurnsLeft
                    ? UiPalette.DangerText
                    : UiPalette.TextMuted;
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, ruleText, in banner, banner.Width - UiMetrics.Space4, ruleColor, UiPalette.TextOutline, UiMetrics.BodyScale);

        // A refusal takes the footer until the next answer, as the tower's window does.
        RectangleF footer = BountyBoardLayout.FooterRect(ox, oy);
        string? footerText = board.Refusal != BountyRefusal.None
            ? BountyTextFormatter.RefusalText(board.Refusal)
            : world.AuthoritativeTimeHour is float hour ? _expiry.For(hour) : null;
        if (footerText is not null)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, footerText, in footer, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }

        int langVersion = GameText.Current.Version;
        int itemCount = world.Items.Rules.ItemCatalog.Count;
        int monsterCount = world.MonsterIds.Count;

        string? tip = null;
        RectangleF tipAnchor = default;
        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            BountyTierSpec spec = c.TierSpec;
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            bool dimmed = (c.State == BountySlotState.Available && !hasActive && noTurnsLeft) || c.State == BountySlotState.Claimed;

            string tierName = BountyTextFormatter.GetTierName(c.Tier);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, tierName, new Vector2(card.X + 66f, card.Y + 5f), 136f, dimmed ? UiPalette.TextMuted : style.Accent, UiPalette.TextOutline, UiMetrics.BodyScale);

            if (c.State == BountySlotState.Completed)
            {
                spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.status.ready"), new Vector2(card.X + 206f, card.Y + 6f), UiPalette.SuccessText, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
            }
            else if (c.State == BountySlotState.Accepted)
            {
                spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.status.active"), new Vector2(card.X + 206f, card.Y + 6f), UiPalette.TextWarm, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
            }

            RectangleF textBox = BountyBoardLayout.TextRect(card);
            string body;
            ColorRgba bodyColor = UiPalette.TextMuted;
            if (c.State == BountySlotState.Available)
            {
                string descKey = !hasActive && noTurnsLeft ? "bounty.exhausted_desc" : "bounty.sealed_desc";
                body = GameText.Get(descKey);
            }
            else
            {
                ObjectiveKey key = new(langVersion, itemCount, monsterCount, c.ObjectiveKind, c.State, c.TargetId, c.CurrentCount, c.RequiredCount);
                if (_objectiveKeys[i] != key)
                {
                    _objectiveKeys[i] = key;
                    _objectiveLines[i] = BountyTextFormatter.FormatObjective(_objectives[i], world, in c);
                }

                body = _objectiveLines[i];
                bodyColor = c.IsReadyToClaim ? UiPalette.SuccessText : UiPalette.TextPrimary;
            }

            if (TwoLineText.Draw(spriteBatch, font, body, in textBox, bodyColor) && mouse is { } point && textBox.Contains(point))
            {
                tip = body;
                tipAnchor = textBox;
            }

            RectangleF rewardBox = BountyBoardLayout.GoldFrameRect(card);
            (int minGold, int maxGold) = GoldRange(in c);
            string goldLine = minGold == maxGold
                ? PowerNumberFormatter.FormatCompact((ulong)maxGold)
                : _goldText[i].Format(
                    "bounty.reward_range",
                    new TextArg("min", PowerNumberFormatter.FormatCompact((ulong)minGold)),
                    new TextArg("max", PowerNumberFormatter.FormatCompact((ulong)maxGold)));
            ColorRgba goldCol = dimmed ? UiPalette.TextMuted : new ColorRgba(248, 210, 104, 255);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, goldLine, new Vector2(rewardBox.X + 19f, rewardBox.Y + 4f), 80f, goldCol, UiPalette.TextOutline, UiMetrics.CaptionScale);

            string diaLine = _diaText[i].Format(
                "bounty.reward_range",
                new TextArg("min", spec.MinDiamonds),
                new TextArg("max", spec.MaxDiamonds));
            ColorRgba diaCol = dimmed ? UiPalette.TextMuted : new ColorRgba(154, 232, 255, 255);
            spriteBatch.DrawOutlinedString(font, diaLine, new Vector2(rewardBox.X + 112f, rewardBox.Y + 4f), diaCol, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);

            string ticketLine = _ticketText[i].Format(
                "bounty.reward_ticket",
                new TextArg("count", spec.MaxTickets));
            ColorRgba ticketCol = dimmed ? UiPalette.TextMuted : new ColorRgba(253, 224, 71, 255);
            spriteBatch.DrawOutlinedString(font, ticketLine, new Vector2(rewardBox.X + 178f, rewardBox.Y + 4f), ticketCol, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);

            RectangleF action = BountyBoardLayout.ActionRect(card);
            string btnText = board.PendingAbandonSlot == c.SlotIndex && c.State == BountySlotState.Accepted
                ? _abandonAskLabel.Format("bounty.abandon_confirm")
                : this.ResolveButtonLabel(c, hasActive, noTurnsLeft);
            (_, bool enabled) = ResolveButton(c, hasActive, noTurnsLeft);
            UiButton.DrawLabel(spriteBatch, font, btnText, in action, UiButton.Resolve(in action, mouse, pointerDown, enabled), UiMetrics.CaptionScale);
        }

        if (tip is not null)
        {
            TwoLineText.DrawTip(spriteBatch, skin, font, tip, in tipAnchor, viewportWidth, viewportHeight);
        }

        spriteBatch.End();
    }

    /// <summary>The gold a card shows: the range of its rank, both ends held to the most the server says it pays.</summary>
    internal static (int Min, int Max) GoldRange(in BountyContractView c) =>
        (Math.Min(c.TierSpec.MinGold, c.RewardGold), Math.Min(c.TierSpec.MaxGold, c.RewardGold));

    /// <summary>Resolves what a card's action button does and whether it can be used.</summary>
    internal static (UiButtonKind Kind, bool Enabled) ResolveButton(BountyContractView c, bool hasActive, bool noTurnsLeft) => c.State switch
    {
        BountySlotState.Available => (UiButtonKind.Primary, !hasActive && !noTurnsLeft),
        BountySlotState.Completed => (UiButtonKind.Primary, true),
        BountySlotState.Accepted when c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial => (UiButtonKind.Primary, true),
        BountySlotState.Accepted => (UiButtonKind.Danger, true),
        BountySlotState.Claimed or _ => (UiButtonKind.Secondary, false),
    };

    private string ResolveButtonLabel(BountyContractView c, bool hasActive, bool noTurnsLeft) => c.State switch
    {
        BountySlotState.Available when hasActive => _lockedLabel.Format("bounty.locked"),
        BountySlotState.Available when noTurnsLeft => _noTurnsLabel.Format("bounty.no_turns"),
        BountySlotState.Available => _acceptLabel.Format("bounty.accept"),
        BountySlotState.Completed => _claimLabel.Format("bounty.claim"),
        BountySlotState.Accepted when c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial => _deliverLabel.Format("bounty.deliver"),
        BountySlotState.Accepted => _abandonLabel.Format("bounty.abandon"),
        BountySlotState.Claimed or _ => _claimedLabel.Format("bounty.claimed"),
    };

    private static string[] CreateEmptyStringArray(int count)
    {
        string[] arr = new string[count];
        Array.Fill(arr, string.Empty);
        return arr;
    }
}
