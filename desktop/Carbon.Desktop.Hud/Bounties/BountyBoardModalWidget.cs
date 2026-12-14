// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items;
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
/// Draws the 4-slot daily bounty board modal (ADR-077) from the latest <see cref="BountyBoardView"/>.
/// </summary>
internal sealed class BountyBoardModalWidget
{
    private readonly CachedText _header = new();
    private readonly CachedText[] _objectives = [new(), new(), new(), new()];
    private readonly ObjectiveKey[] _objectiveKeys = [default, default, default, default];
    private readonly string[] _objectiveLines = [string.Empty, string.Empty, string.Empty, string.Empty];
    private readonly CachedText[] _progress = [new(), new(), new(), new()];
    private readonly CachedText _acceptLabel = new();
    private readonly CachedText _claimLabel = new();
    private readonly CachedText _deliverLabel = new();
    private readonly CachedText _abandonLabel = new();
    private readonly CachedText _claimedLabel = new();

    private readonly record struct ObjectiveKey(
        int LangVersion,
        int ItemCount,
        int MonsterCount,
        BountyObjectiveKind ObjectiveKind,
        ushort TargetId,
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

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawWindow(spriteBatch, BountyBoardLayout.PanelRect(ox, oy), UiPalette.BorderOuter, bodyAlpha: 246);

        RectangleF close = BountyBoardLayout.CloseRect(ox, oy);
        bool hoverClose = mouse.HasValue && close.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, in close, hoverClose ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            skin.DrawCard(spriteBatch, card, c.IsReadyToClaim ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle, bodyAlpha: 236);

            if (c.State != BountySlotState.Claimed)
            {
                RectangleF action = BountyBoardLayout.ActionRect(card);
                bool hoverAction = mouse.HasValue && action.Contains(mouse.Value);
                ColorRgba fill = c.State == BountySlotState.Available || c.IsReadyToClaim
                    ? (hoverAction ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill)
                    : (hoverAction ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
                ColorRgba border = c.State == BountySlotState.Accepted ? UiPalette.BorderSubtle : UiPalette.ConfirmBorder;
                skin.DrawButton(spriteBatch, in action, fill, border);
            }
        }

        int langVersion = GameText.Current.Version;
        int itemCount = world.Items.Rules.ItemCatalog.Count;
        int monsterCount = world.MonsterIds.Count;
        string header = _header.Format("bounty.title", new TextArg("day", board.DayNumber));
        spriteBatch.DrawOutlinedString(font, header, new Vector2(ox + BountyBoardLayout.Pad, oy + 12f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1.0f);

        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            ObjectiveKey key = new(langVersion, itemCount, monsterCount, c.ObjectiveKind, c.TargetId, c.RequiredCount);
            if (_objectiveKeys[i] != key)
            {
                _objectiveKeys[i] = key;
                _objectiveLines[i] = BountyTextFormatter.FormatObjective(_objectives[i], world, in c);
            }

            string kindLabel = _objectiveLines[i];
            string progressLabel = _progress[i].Format(
                "bounty.progress_reward",
                new TextArg("cur", c.CurrentCount),
                new TextArg("req", c.RequiredCount),
                new TextArg("gold", c.RewardGold),
                new TextArg("xp", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(c.RewardPotential)),
                new TextArg("diamonds", c.RewardDiamonds));

            spriteBatch.DrawOutlinedString(font, kindLabel, new Vector2(card.X + 12f, card.Y + 10f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1.0f);
            spriteBatch.DrawOutlinedString(font, progressLabel, new Vector2(card.X + 12f, card.Y + 36f), UiPalette.TextMuted, UiPalette.TextOutline, 1, 0.9f);

            RectangleF action = BountyBoardLayout.ActionRect(card);
            if (c.State != BountySlotState.Claimed)
            {
                string btnText = c.State switch
                {
                    BountySlotState.Available => _acceptLabel.Format("bounty.accept"),
                    BountySlotState.Completed => _claimLabel.Format("bounty.claim"),
                    BountySlotState.Accepted => c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial
                        ? _deliverLabel.Format("bounty.deliver")
                        : _abandonLabel.Format("bounty.abandon"),
                    BountySlotState.Claimed or _ => string.Empty,
                };
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, btnText, in action, UiPalette.TextWarm, UiPalette.TextOutline);
            }
            else
            {
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, _claimedLabel.Format("bounty.claimed"), in action, UiPalette.TextMuted, UiPalette.TextOutline);
            }
        }

        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        UiGlyphs.DrawClose(geometryBatch, in close, UiPalette.TextPrimary);
        geometryBatch.End();
    }
}
