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
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Compact HUD tracker displaying the player's active daily bounty contract with tier accent and progress bar (ADR-077).
/// </summary>
internal sealed class BountyTrackerWidget
{
    private const float Width = 252f;
    private const float CardH = 56f;
    private const float CardGap = 6f;
    private const float MarginRight = 14f;

    private readonly CachedText _header = new();
    private readonly CachedText _readyLabel = new();
    private readonly BountyExpiryText _expiry = new();
    private readonly BountyObjectiveKind[] _rowKinds = new BountyObjectiveKind[BountyBoardLayout.MaxSlots];
    private readonly ushort[] _rowTargets = new ushort[BountyBoardLayout.MaxSlots];
    private readonly ushort[] _rowCurrents = new ushort[BountyBoardLayout.MaxSlots];
    private readonly ushort[] _rowRequireds = new ushort[BountyBoardLayout.MaxSlots];
    private readonly bool[] _rowReady = new bool[BountyBoardLayout.MaxSlots];
    private readonly int[] _rowLangVersions = [-1, -1, -1, -1, -1, -1, -1, -1];
    private readonly int[] _rowItemCounts = [-1, -1, -1, -1, -1, -1, -1, -1];
    private readonly int[] _rowMonsterCounts = [-1, -1, -1, -1, -1, -1, -1, -1];
    private readonly string[] _rowTargetsText = [string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty];
    private readonly string[] _rowCountsText = [string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty];

    /// <summary>Gets the card of the accepted contract in <paramref name="row"/>.</summary>
    public static RectangleF Rect(int viewportWidth, float top, int row) =>
        new(viewportWidth - Width - MarginRight, top + (row * (CardH + CardGap)), Width, CardH);

    /// <summary>Draws the tracker card background in the skin pass.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        int viewportWidth,
        float topY)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);

        IReadOnlyList<BountyContractView> contracts = world.BountyBoard.Contracts;
        int row = 0;
        for (int i = 0; i < contracts.Count && row < BountyBoardLayout.MaxSlots; i++)
        {
            BountyContractView c = contracts[i];
            if (c.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                continue;
            }

            ColorRgba border = c.IsReadyToClaim ? UiPalette.ConfirmBorder : BountyTierPalette.For(c.Tier).Rim;
            skin.DrawCard(spriteBatch, Rect(viewportWidth, topY, row), border, bodyAlpha: 218);
            row++;
        }
    }

    /// <summary>Draws the left tier stripe, diamond pip, and progress bar in the geometry pass.</summary>
    public void DrawGeometry(
        GeometryBatch geometryBatch,
        IWorldReadModel world,
        int viewportWidth,
        float topY)
    {
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(world);

        IReadOnlyList<BountyContractView> contracts = world.BountyBoard.Contracts;
        float x = viewportWidth - Width - MarginRight;
        int row = 0;
        for (int i = 0; i < contracts.Count && row < BountyBoardLayout.MaxSlots; i++)
        {
            BountyContractView c = contracts[i];
            if (c.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                continue;
            }

            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            ColorRgba accent = c.IsReadyToClaim ? UiPalette.ConfirmBorder : style.Accent;
            float ry = topY + (row * (CardH + CardGap));

            geometryBatch.FillRectangle(new RectangleF(x + 3f, ry + 6f, 3f, CardH - 12f), accent);
            BountyTierPalette.DrawDiamondPip(geometryBatch, new Vector2(x + 15f, ry + 14f), 3.5f, accent);

            RectangleF bar = new(x + 12f, ry + CardH - 10f, Width - 24f, 4f);
            float ratio = c.RequiredCount > 0 ? Math.Clamp((float)c.CurrentCount / c.RequiredCount, 0f, 1f) : 0f;
            BountyTierPalette.DrawProgressBar(geometryBatch, in bar, ratio, accent);
            row++;
        }
    }

    /// <summary>Draws the tracker title and active contract progress in the text pass.</summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        int viewportWidth,
        float topY)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(world);

        IReadOnlyList<BountyContractView> contracts = world.BountyBoard.Contracts;
        float x = viewportWidth - Width - MarginRight;
        int row = 0;
        int langVersion = GameText.Current.Version;
        int itemCount = world.Items.Rules.ItemCatalog.Count;
        int monsterCount = world.MonsterIds.Count;

        for (int i = 0; i < contracts.Count && row < BountyBoardLayout.MaxSlots; i++)
        {
            BountyContractView c = contracts[i];
            if (c.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                continue;
            }

            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            float ry = topY + (row * (CardH + CardGap));
            string header = _header.Format("bounty.tracker_header", new TextArg("tier", BountyTextFormatter.GetTierName(c.Tier)));
            spriteBatch.DrawOutlinedString(font, header, new Vector2(x + 24f, ry + 6f), style.Accent, UiPalette.TextOutline, 1, 0.82f);

            (string targetText, string countText) = this.GetOrFormatRow(row, world, in c, langVersion, itemCount, monsterCount);
            spriteBatch.DrawOutlinedString(font, targetText, new Vector2(x + 12f, ry + 24f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, 0.85f);

            float countWidth = font.MeasureString(countText, Carbon.Graphics.Fonts.Layout.TextLayoutOptions.Default, 0.85f).Width;
            ColorRgba countCol = c.IsReadyToClaim ? UiPalette.ConfirmBorder : UiPalette.TextWarm;
            spriteBatch.DrawOutlinedString(font, countText, new Vector2(x + Width - 12f - countWidth, ry + 24f), countCol, UiPalette.TextOutline, 1, 0.85f);
            row++;
        }

        if (row > 0 && world.AuthoritativeTimeHour is float hour)
        {
            Vector2 below = new(x + 12f, topY + (row * (CardH + CardGap)));
            spriteBatch.DrawOutlinedString(font, _expiry.For(hour), below, UiPalette.TextWarm, UiPalette.TextOutline, 1, 0.78f);
        }
    }

    private (string Target, string Count) GetOrFormatRow(
        int row,
        IWorldReadModel world,
        in BountyContractView c,
        int langVersion,
        int itemCount,
        int monsterCount)
    {
        bool ready = c.IsReadyToClaim;
        if (_rowLangVersions[row] == langVersion &&
            _rowItemCounts[row] == itemCount &&
            _rowMonsterCounts[row] == monsterCount &&
            _rowKinds[row] == c.ObjectiveKind &&
            _rowTargets[row] == c.TargetId &&
            _rowCurrents[row] == c.CurrentCount &&
            _rowRequireds[row] == c.RequiredCount &&
            _rowReady[row] == ready)
        {
            return (_rowTargetsText[row], _rowCountsText[row]);
        }

        string target = BountyTextFormatter.ResolveTargetName(world, c.ObjectiveKind, c.TargetId);
        string count = ready
            ? _readyLabel.Format("bounty.ready")
            : string.Create(CultureInfo.InvariantCulture, $"{c.CurrentCount}/{c.RequiredCount}");

        _rowLangVersions[row] = langVersion;
        _rowItemCounts[row] = itemCount;
        _rowMonsterCounts[row] = monsterCount;
        _rowKinds[row] = c.ObjectiveKind;
        _rowTargets[row] = c.TargetId;
        _rowCurrents[row] = c.CurrentCount;
        _rowRequireds[row] = c.RequiredCount;
        _rowReady[row] = ready;
        _rowTargetsText[row] = target;
        _rowCountsText[row] = count;
        return (target, count);
    }
}
