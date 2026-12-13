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
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Compact HUD tracker displaying active or ready-to-claim daily bounty contracts (ADR-077).
/// </summary>
internal sealed class BountyTrackerWidget
{
    private const float Width = 248f;
    private const float RowH = 22f;
    private const float HeaderH = 24f;
    private const float MarginRight = 14f;

    private readonly CachedText _title = new();
    private readonly CachedText _readyLabel = new();
    private readonly BountyObjectiveKind[] _rowKinds = new BountyObjectiveKind[BountyBoardLayout.MaxSlots];
    private readonly ushort[] _rowTargets = new ushort[BountyBoardLayout.MaxSlots];
    private readonly ushort[] _rowCurrents = new ushort[BountyBoardLayout.MaxSlots];
    private readonly ushort[] _rowRequireds = new ushort[BountyBoardLayout.MaxSlots];
    private readonly bool[] _rowReady = new bool[BountyBoardLayout.MaxSlots];
    private readonly int[] _rowLangVersions = [-1, -1, -1, -1];
    private readonly int[] _rowItemCounts = [-1, -1, -1, -1];
    private readonly int[] _rowMonsterCounts = [-1, -1, -1, -1];
    private readonly string[] _rowLines = [string.Empty, string.Empty, string.Empty, string.Empty];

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

        int activeCount = CountActive(world.BountyBoard.Contracts);
        if (activeCount == 0)
        {
            return;
        }

        float height = HeaderH + (activeCount * RowH) + 8f;
        float x = viewportWidth - Width - MarginRight;
        skin.DrawCard(spriteBatch, new RectangleF(x, topY, Width, height), UiPalette.BorderSubtle, bodyAlpha: 205);
    }

    /// <summary>Draws the tracker title and active contract rows in the text pass.</summary>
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
        int activeCount = CountActive(contracts);
        if (activeCount == 0)
        {
            return;
        }

        float x = viewportWidth - Width - MarginRight;
        spriteBatch.DrawOutlinedString(font, _title.Format("bounty.tracker_title"), new Vector2(x + 10f, topY + 6f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 0.9f);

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

            float ry = topY + HeaderH + (row * RowH);
            string line = this.GetOrFormatRowLine(row, world, in c, langVersion, itemCount, monsterCount);
            ColorRgba color = c.IsReadyToClaim ? UiPalette.ConfirmBorder : UiPalette.TextMuted;
            spriteBatch.DrawOutlinedString(font, line, new Vector2(x + 12f, ry), color, UiPalette.TextOutline, 1, 0.85f);
            row++;
        }
    }

    private string GetOrFormatRowLine(int row, IWorldReadModel world, in BountyContractView c, int langVersion, int itemCount, int monsterCount)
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
            return _rowLines[row];
        }

        string target = BountyTextFormatter.ResolveTargetName(world, c.ObjectiveKind, c.TargetId);
        string line = ready
            ? string.Create(CultureInfo.InvariantCulture, $"{target}: {_readyLabel.Format("bounty.ready")}")
            : string.Create(CultureInfo.InvariantCulture, $"{target}: {c.CurrentCount}/{c.RequiredCount}");

        _rowLangVersions[row] = langVersion;
        _rowItemCounts[row] = itemCount;
        _rowMonsterCounts[row] = monsterCount;
        _rowKinds[row] = c.ObjectiveKind;
        _rowTargets[row] = c.TargetId;
        _rowCurrents[row] = c.CurrentCount;
        _rowRequireds[row] = c.RequiredCount;
        _rowReady[row] = ready;
        _rowLines[row] = line;
        return line;
    }

    private static int CountActive(IReadOnlyList<BountyContractView> contracts)
    {
        int activeCount = 0;
        for (int i = 0; i < contracts.Count; i++)
        {
            if (contracts[i].State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                activeCount++;
            }
        }

        return activeCount;
    }
}
