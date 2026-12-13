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
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Compact HUD tracker displaying active or ready-to-claim daily bounty contracts (ADR-077).
/// </summary>
public static class BountyTrackerWidget
{
    private const float Width = 248f;
    private const float RowH = 22f;
    private const float HeaderH = 24f;
    private const float MarginRight = 14f;
    private const float TopOffset = 212f;

    /// <summary>Draws the active bounty tracker if the player has any accepted or completed contracts.</summary>
    public static void Render(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        IWorldBountyView bounties,
        int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(bounties);

        IReadOnlyList<BountyContractView> contracts = bounties.Contracts;
        int activeCount = 0;
        for (int i = 0; i < contracts.Count; i++)
        {
            if (contracts[i].State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                activeCount++;
            }
        }

        if (activeCount == 0)
        {
            return;
        }

        float height = HeaderH + (activeCount * RowH) + 8f;
        float x = viewportWidth - Width - MarginRight;
        float y = TopOffset;

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawCard(spriteBatch, new RectangleF(x, y, Width, height), UiPalette.BorderSubtle, bodyAlpha: 205);
        spriteBatch.DrawOutlinedString(font, GameText.Get("bounty.tracker_title"), new Vector2(x + 10f, y + 6f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 0.9f);

        int row = 0;
        for (int i = 0; i < contracts.Count; i++)
        {
            BountyContractView c = contracts[i];
            if (c.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                continue;
            }

            float ry = y + HeaderH + (row * RowH);
            string target = BountyBoardModalWidget.ResolveTargetName(world, c.ObjectiveKind, c.TargetId);
            string tag = c.IsReadyToClaim
                ? GameText.Get("bounty.ready")
                : string.Create(CultureInfo.InvariantCulture, $"{c.CurrentCount}/{c.RequiredCount}");
            string line = string.Create(CultureInfo.InvariantCulture, $"{target}: {tag}");
            ColorRgba color = c.IsReadyToClaim ? UiPalette.ConfirmBorder : UiPalette.TextMuted;
            spriteBatch.DrawOutlinedString(font, line, new Vector2(x + 12f, ry), color, UiPalette.TextOutline, 1, 0.85f);
            row++;
        }

        spriteBatch.End();
    }
}
