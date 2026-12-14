// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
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
/// Dark-fantasy 4-tier mystery bounty board modal (ADR-077): hides monster targets until accepted, frames
/// randomized gold ranges per rank, and enforces a single active contract at a time.
/// </summary>
internal sealed class BountyBoardModalWidget
{
    private readonly CachedText _header = new();
    private readonly CachedText _activeLimit = new();
    private readonly CachedText[] _objectives = [new(), new(), new(), new()];
    private readonly ObjectiveKey[] _objectiveKeys = [default, default, default, default];
    private readonly string[] _objectiveLines = [string.Empty, string.Empty, string.Empty, string.Empty];
    private readonly CachedText[] _goldText = [new(), new(), new(), new()];
    private readonly CachedText[] _bonusText = [new(), new(), new(), new()];
    private readonly CachedText _acceptLabel = new();
    private readonly CachedText _lockedLabel = new();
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

        // Pass 1: Skins (outer window, close button, header active badge, rule banner, cards, action buttons)
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawWindow(spriteBatch, BountyBoardLayout.PanelRect(ox, oy), UiPalette.BorderOuter, bodyAlpha: 248);

        RectangleF close = BountyBoardLayout.CloseRect(ox, oy);
        bool hoverClose = mouse.HasValue && close.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, in close, hoverClose ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        RectangleF activeBadge = BountyBoardLayout.ActiveBadgeRect(ox, oy);
        skin.DrawCard(spriteBatch, in activeBadge, hasActive ? UiPalette.BorderActive : UiPalette.BorderSubtle, bodyAlpha: 225);

        RectangleF banner = BountyBoardLayout.BannerRect(ox, oy);
        ColorRgba bannerBorder = hasReady ? UiPalette.ConfirmBorder : hasActive ? UiPalette.BorderActive : UiPalette.BorderSubtle;
        skin.DrawCard(spriteBatch, in banner, bannerBorder, bodyAlpha: 225);

        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            ColorRgba cardBorder = c.IsReadyToClaim
                ? UiPalette.ConfirmBorder
                : c.State == BountySlotState.Accepted
                    ? style.Accent
                    : c.State == BountySlotState.Claimed
                        ? UiPalette.BorderSubtle
                        : style.Rim;
            skin.DrawCard(spriteBatch, in card, cardBorder, bodyAlpha: c.State == BountySlotState.Claimed ? (byte)195 : (byte)238);

            RectangleF action = BountyBoardLayout.ActionRect(card);
            bool hoverAction = mouse.HasValue && action.Contains(mouse.Value);
            (ColorRgba btnFill, ColorRgba btnBorder) = ResolveButtonStyle(c, hasActive, hoverAction);
            skin.DrawButton(spriteBatch, in action, btnFill, btnBorder);
        }

        spriteBatch.End();

        // Pass 2: Procedural vector crests, gold range frames, coin/diamond pips, progress bars, and close X
        geometryBatch.Begin(screenProj);
        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            bool dimmed = c.State == BountySlotState.Claimed;

            ColorRgba stripeCol = c.IsReadyToClaim ? UiPalette.ConfirmBorder : dimmed ? UiPalette.BorderSubtle : style.Accent;
            geometryBatch.FillRectangle(new RectangleF(card.X + 3f, card.Y + 7f, 3f, card.Height - 14f), stripeCol);

            BountyTierPalette.DrawCrest(geometryBatch, BountyBoardLayout.CrestRect(card), c.Tier, dimmed);

            if (c.State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                RectangleF bar = BountyBoardLayout.ProgressBarRect(card);
                float ratio = c.RequiredCount > 0 ? Math.Clamp((float)c.CurrentCount / c.RequiredCount, 0f, 1f) : 0f;
                BountyTierPalette.DrawProgressBar(geometryBatch, in bar, ratio, c.IsReadyToClaim ? UiPalette.ConfirmBorder : style.Accent);
            }

            RectangleF goldBox = BountyBoardLayout.GoldFrameRect(card);
            ColorRgba goldFill = dimmed ? new ColorRgba(14, 15, 18, 200) : new ColorRgba(26, 20, 10, 236);
            ColorRgba goldRim = dimmed ? UiPalette.BorderSubtle : new ColorRgba(196, 152, 62, 225);
            geometryBatch.FillRectangle(goldBox, goldFill);
            geometryBatch.DrawRectangle(goldBox, goldRim, 1.2f);
            BountyTierPalette.DrawGoldCoin(geometryBatch, new Vector2(goldBox.X + 12f, goldBox.Y + (goldBox.Height * 0.5f)), 5f, dimmed);

            ColorRgba diamondCol = dimmed ? new ColorRgba(90, 110, 120, 180) : new ColorRgba(96, 210, 252, 255);
            BountyTierPalette.DrawDiamondPip(geometryBatch, new Vector2(goldBox.Right + 14f, goldBox.Y + (goldBox.Height * 0.5f)), 4.5f, diamondCol);
        }

        UiGlyphs.DrawClose(geometryBatch, in close, UiPalette.TextPrimary);
        geometryBatch.End();

        // Pass 3: Crisp text labels, numerals, sealed descriptions, gold ranges, and buttons
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        string header = _header.Format("bounty.title", new TextArg("day", board.DayNumber));
        spriteBatch.DrawOutlinedString(font, header, new Vector2(ox + BountyBoardLayout.Pad, oy + 12f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1.0f);

        string activeText = _activeLimit.Format("bounty.active_limit", new TextArg("count", hasActive ? 1 : 0));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, activeText, in activeBadge, hasActive ? UiPalette.TextWarm : UiPalette.TextMuted, UiPalette.TextOutline, 0.85f);

        string ruleText = hasReady
            ? GameText.Get("bounty.rule_ready")
            : hasActive
                ? GameText.Get("bounty.rule_busy")
                : GameText.Get("bounty.rule_idle");
        ColorRgba ruleColor = hasReady ? UiPalette.ConfirmBorder : hasActive ? UiPalette.TextWarm : UiPalette.TextMuted;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, ruleText, in banner, ruleColor, UiPalette.TextOutline, 0.82f);

        int langVersion = GameText.Current.Version;
        int itemCount = world.Items.Rules.ItemCatalog.Count;
        int monsterCount = world.MonsterIds.Count;

        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            BountyTierSpec spec = c.TierSpec;
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            bool dimmed = c.State == BountySlotState.Claimed;

            string tierName = BountyTextFormatter.GetTierName(c.Tier);
            spriteBatch.DrawOutlinedString(font, tierName, new Vector2(card.X + 80f, card.Y + 8f), dimmed ? UiPalette.TextMuted : style.Accent, UiPalette.TextOutline, 1, 0.96f);

            if (c.State == BountySlotState.Completed)
            {
                spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.status.ready"), new Vector2(card.X + 206f, card.Y + 9f), UiPalette.ConfirmBorder, UiPalette.TextOutline, 1, 0.82f);
            }
            else if (c.State == BountySlotState.Accepted)
            {
                spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.status.active"), new Vector2(card.X + 206f, card.Y + 9f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 0.82f);
            }

            if (c.State == BountySlotState.Available)
            {
                spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.sealed_desc"), new Vector2(card.X + 80f, card.Y + 29f), UiPalette.TextMuted, UiPalette.TextOutline, 1, 0.86f);
            }
            else if (c.State == BountySlotState.Claimed)
            {
                spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.completed_desc"), new Vector2(card.X + 80f, card.Y + 29f), UiPalette.TextMuted, UiPalette.TextOutline, 1, 0.86f);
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
                spriteBatch.DrawOutlinedString(font, _objectiveLines[i], new Vector2(card.X + 80f, card.Y + 28f), objCol, UiPalette.TextOutline, 1, 0.88f);
            }

            RectangleF goldBox = BountyBoardLayout.GoldFrameRect(card);
            string goldLine = dimmed
                ? _goldText[i].Format("bounty.gold_claimed", new TextArg("gold", c.RewardGold.ToString("N0", CultureInfo.InvariantCulture)))
                : _goldText[i].Format(
                    "bounty.gold_range",
                    new TextArg("min", spec.MinGold.ToString("N0", CultureInfo.InvariantCulture)),
                    new TextArg("max", spec.MaxGold.ToString("N0", CultureInfo.InvariantCulture)));
            ColorRgba goldTextCol = dimmed ? UiPalette.TextMuted : new ColorRgba(248, 210, 104, 255);
            spriteBatch.DrawOutlinedString(font, goldLine, new Vector2(goldBox.X + 22f, goldBox.Y + 4f), goldTextCol, UiPalette.TextOutline, 1, 0.82f);

            string bonusLine = _bonusText[i].Format(
                "bounty.bonus_reward",
                new TextArg("xp", PowerNumberFormatter.FormatCompact(spec.RewardPotential)),
                new TextArg("diamonds", spec.RewardDiamonds));
            spriteBatch.DrawOutlinedString(font, bonusLine, new Vector2(goldBox.Right + 24f, goldBox.Y + 4f), UiPalette.TextMuted, UiPalette.TextOutline, 1, 0.80f);

            RectangleF action = BountyBoardLayout.ActionRect(card);
            (string btnText, ColorRgba btnTextCol) = this.ResolveButtonLabel(c, hasActive);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, btnText, in action, btnTextCol, UiPalette.TextOutline, 0.88f);
        }

        spriteBatch.End();
    }

    private static (ColorRgba Fill, ColorRgba Border) ResolveButtonStyle(BountyContractView c, bool hasActive, bool hover) => c.State switch
    {
        BountySlotState.Available when !hasActive => (hover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder),
        BountySlotState.Available => (UiPalette.SlotFill, UiPalette.BorderSubtle),
        BountySlotState.Completed => (hover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder),
        BountySlotState.Accepted when c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial =>
            (hover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder),
        BountySlotState.Accepted => (hover ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder),
        BountySlotState.Claimed or _ => (UiPalette.SlotFill, UiPalette.BorderSubtle),
    };

    private (string Label, ColorRgba Color) ResolveButtonLabel(BountyContractView c, bool hasActive) => c.State switch
    {
        BountySlotState.Available when !hasActive => (_acceptLabel.Format("bounty.accept"), UiPalette.TextWarm),
        BountySlotState.Available => (_lockedLabel.Format("bounty.locked"), UiPalette.TextMuted),
        BountySlotState.Completed => (_claimLabel.Format("bounty.claim"), UiPalette.TextWarm),
        BountySlotState.Accepted when c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial =>
            (_deliverLabel.Format("bounty.deliver"), UiPalette.TextWarm),
        BountySlotState.Accepted => (_abandonLabel.Format("bounty.abandon"), UiPalette.TextPrimary),
        BountySlotState.Claimed or _ => (_claimedLabel.Format("bounty.claimed"), UiPalette.TextMuted),
    };
}
