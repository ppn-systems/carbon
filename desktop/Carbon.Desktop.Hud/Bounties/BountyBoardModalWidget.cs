// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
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
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Draws the 4-slot daily bounty board modal (ADR-077) from the latest <see cref="IWorldBountyView"/>.
/// </summary>
public static class BountyBoardModalWidget
{
    private const float PanelW = 560f;
    private const float PanelH = 400f;
    private const float Pad = 18f;
    private const float HeaderH = 38f;
    private const float CardH = 74f;
    private const float CardGap = 8f;
    private const float ButtonW = 104f;
    private const float ButtonH = 28f;

    /// <summary>Draws the bounty board modal.</summary>
    public static void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        IWorldBountyView bounties,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float backdropFade = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(bounties);

        float ox = MathF.Floor((viewportWidth - PanelW) * 0.5f);
        float oy = MathF.Floor((viewportHeight - PanelH) * 0.5f);

        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(
            new RectangleF(0f, 0f, viewportWidth, viewportHeight),
            new ColorRgba(4, 6, 12, ModalTransition.ScaleAlpha(138, backdropFade)));
        geometryBatch.End();

        IReadOnlyList<BountyContractView> contracts = bounties.Contracts;

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawWindow(spriteBatch, new RectangleF(ox, oy, PanelW, PanelH), UiPalette.BorderOuter, bodyAlpha: 246);

        RectangleF close = CloseRect(ox, oy);
        bool hoverClose = mouse.HasValue && close.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, in close, hoverClose ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        int count = Math.Min(contracts.Count, 4);
        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            RectangleF card = CardRect(ox, oy, i);
            skin.DrawCard(spriteBatch, card, c.IsReadyToClaim ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle, bodyAlpha: 236);

            if (c.State != BountySlotState.Claimed)
            {
                RectangleF action = ActionRect(card);
                bool hoverAction = mouse.HasValue && action.Contains(mouse.Value);
                ColorRgba fill = c.State == BountySlotState.Available || c.IsReadyToClaim
                    ? (hoverAction ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill)
                    : (hoverAction ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
                ColorRgba border = c.State == BountySlotState.Accepted ? UiPalette.BorderSubtle : UiPalette.ConfirmBorder;
                skin.DrawButton(spriteBatch, in action, fill, border);
            }
        }

        string header = GameText.Format("bounty.title", new TextArg("day", bounties.DayNumber.ToString(CultureInfo.InvariantCulture)));
        spriteBatch.DrawOutlinedString(font, header, new Vector2(ox + Pad, oy + 12f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1.0f);
        spriteBatch.DrawOutlinedString(font, "X", new Vector2(close.X + 9f, close.Y + 5f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1.0f);

        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            RectangleF card = CardRect(ox, oy, i);
            string kindLabel = FormatObjective(world, c);
            string progressLabel = GameText.Format(
                "bounty.progress_reward",
                new TextArg("cur", c.CurrentCount.ToString(CultureInfo.InvariantCulture)),
                new TextArg("req", c.RequiredCount.ToString(CultureInfo.InvariantCulture)),
                new TextArg("gold", c.RewardGold.ToString(CultureInfo.InvariantCulture)),
                new TextArg("xp", c.RewardXp.ToString(CultureInfo.InvariantCulture)));

            spriteBatch.DrawOutlinedString(font, kindLabel, new Vector2(card.X + 12f, card.Y + 10f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1.0f);
            spriteBatch.DrawOutlinedString(font, progressLabel, new Vector2(card.X + 12f, card.Y + 36f), UiPalette.TextMuted, UiPalette.TextOutline, 1, 0.9f);

            RectangleF action = ActionRect(card);
            if (c.State != BountySlotState.Claimed)
            {
                string btnText = c.State switch
                {
                    BountySlotState.Available => GameText.Get("bounty.accept"),
                    BountySlotState.Completed => GameText.Get("bounty.claim"),
                    BountySlotState.Accepted => c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial
                        ? GameText.Get("bounty.deliver")
                        : GameText.Get("bounty.abandon"),
                    BountySlotState.Claimed or _ => string.Empty,
                };
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, btnText, in action, UiPalette.TextWarm, UiPalette.TextOutline);
            }
            else
            {
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("bounty.claimed"), in action, UiPalette.TextMuted, UiPalette.TextOutline);
            }
        }

        spriteBatch.End();
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="mouse"/> hits the modal close button or panel bounds.</summary>
    public static bool ContainsPoint(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        float ox = MathF.Floor((viewportWidth - PanelW) * 0.5f);
        float oy = MathF.Floor((viewportHeight - PanelH) * 0.5f);
        return new RectangleF(ox, oy, PanelW, PanelH).Contains(mouse);
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="mouse"/> hits the modal close button.</summary>
    public static bool TryHitClose(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        float ox = MathF.Floor((viewportWidth - PanelW) * 0.5f);
        float oy = MathF.Floor((viewportHeight - PanelH) * 0.5f);
        return CloseRect(ox, oy).Contains(mouse);
    }

    /// <summary>Returns the contract slot index if <paramref name="mouse"/> hits a contract action button.</summary>
    public static bool TryHitAction(Vector2 mouse, int viewportWidth, int viewportHeight, int contractCount, out byte slotIndex)
    {
        float ox = MathF.Floor((viewportWidth - PanelW) * 0.5f);
        float oy = MathF.Floor((viewportHeight - PanelH) * 0.5f);
        int count = Math.Min(contractCount, 4);
        for (int i = 0; i < count; i++)
        {
            if (ActionRect(CardRect(ox, oy, i)).Contains(mouse))
            {
                slotIndex = (byte)i;
                return true;
            }
        }

        slotIndex = 0;
        return false;
    }

    internal static string ResolveTargetName(IWorldReadModel world, BountyObjectiveKind kind, ushort targetId)
    {
        if (kind == BountyObjectiveKind.DeliverMaterial)
        {
            if (world.Items.Rules.ItemCatalog.TryGet(targetId, out ItemCatalogEntry? item))
            {
                return GameText.ItemName(item.Code, item.Name);
            }

            return string.Create(CultureInfo.InvariantCulture, $"#{targetId}");
        }

        if (world.ResolveMonsterNameKey(targetId) is { } monsterKey)
        {
            return GameText.Get(monsterKey);
        }

        return string.Create(CultureInfo.InvariantCulture, $"#{targetId}");
    }

    private static RectangleF CloseRect(float ox, float oy) => new(ox + PanelW - 34f, oy + 8f, 26f, 24f);

    private static RectangleF CardRect(float ox, float oy, int index) =>
        new(ox + Pad, oy + HeaderH + 10f + (index * (CardH + CardGap)), PanelW - (Pad * 2f), CardH);

    private static RectangleF ActionRect(RectangleF card) =>
        new(card.X + card.Width - ButtonW - 12f, card.Y + ((card.Height - ButtonH) * 0.5f), ButtonW, ButtonH);

    private static string FormatObjective(IWorldReadModel world, BountyContractView c)
    {
        string target = ResolveTargetName(world, c.ObjectiveKind, c.TargetId);
        string count = c.RequiredCount.ToString(CultureInfo.InvariantCulture);
        return c.ObjectiveKind switch
        {
            BountyObjectiveKind.KillOverworldMonster => GameText.Format("bounty.obj.overworld", new TextArg("target", target), new TextArg("count", count)),
            BountyObjectiveKind.KillCavernMonster => GameText.Format("bounty.obj.cavern", new TextArg("target", target), new TextArg("count", count)),
            BountyObjectiveKind.DeliverMaterial => GameText.Format("bounty.obj.deliver", new TextArg("target", target), new TextArg("count", count)),
            BountyObjectiveKind.KillBossOrElite => GameText.Format("bounty.obj.boss", new TextArg("target", target), new TextArg("count", count)),
            BountyObjectiveKind.None or _ => target,
        };
    }
}
