// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Compact HUD tracker displaying the player's active daily bounty contract with tier accent and progress bar (ADR-077).
/// </summary>
internal sealed class BountyTrackerWidget
{
    private const float Width = HudColumnLayout.ColumnWidth;
    private const float Padding = 10f;

    /// <summary>Height of one contract's card with its target on one line.</summary>
    internal const float CardHeight = 54f;

    private const float NameTop = 23f;
    private const float NameLineHeight = 17f;

    /// <summary>Height of the plate that says the contract waits.</summary>
    internal const float WaitsHeight = 38f;

    private const float NoteLineHeight = 15f;
    private const float NameGap = 8f;

    private readonly CachedText _header = new();
    private readonly CachedText _readyLabel = new();
    private readonly HudTwoLineText _waitsLines = new();
    private readonly HudTwoLineText[] _rowNameLines = CreateLines();
    private readonly float[] _rowHeights = new float[BountyBoardLayout.MaxSlots];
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

    /// <summary>Gets the card of an accepted contract that starts at <paramref name="top"/>.</summary>
    public static RectangleF Rect(int viewportWidth, float top, float height = CardHeight) =>
        HudColumnLayout.GetCardRect(viewportWidth, top, height);

    /// <summary>Gets the room the target's name has beside a count or a word for "ready" of <paramref name="countWidth"/>.</summary>
    internal static float NameWidth(float countWidth) => Width - (Padding * 2f) - MathF.Ceiling(countWidth) - NameGap;

    /// <summary>Gets how many contracts have a row: the accepted and the finished ones.</summary>
    internal static int Rows(IWorldReadModel world)
    {
        IReadOnlyList<BountyContractView> contracts = world.BountyBoard.Contracts;
        int rows = 0;
        for (int i = 0; i < contracts.Count && rows < BountyBoardLayout.MaxSlots; i++)
        {
            if (contracts[i].State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                rows++;
            }
        }

        return rows;
    }

    /// <summary>
    /// Formats the rows, breaks each target's name over one or two lines and gets the height of each row, top first.
    /// </summary>
    public ReadOnlySpan<float> Prepare(IWorldReadModel world, BitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(font);
        IReadOnlyList<BountyContractView> contracts = world.BountyBoard.Contracts;
        int langVersion = GameText.Current.Version;
        int row = 0;
        for (int i = 0; i < contracts.Count && row < BountyBoardLayout.MaxSlots; i++)
        {
            BountyContractView c = contracts[i];
            if (c.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                continue;
            }

            (string target, string count) = this.GetOrFormatRow(row, world, in c, langVersion, world.Items.Rules.ItemCatalog.Count, world.MonsterIds.Count);
            float countWidth = font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            _rowNameLines[row].Fit(font, target, NameWidth(countWidth), UiMetrics.BodyScale, keepCompany: true);
            _rowHeights[row] = CardHeight + ((_rowNameLines[row].Lines - 1) * NameLineHeight);
            row++;
        }

        return _rowHeights.AsSpan(0, row);
    }

    /// <summary>Draws the tracker card background in the skin pass.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        HudColumnFit fit,
        int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);

        IReadOnlyList<BountyContractView> contracts = world.BountyBoard.Contracts;
        int row = 0;
        for (int i = 0; i < contracts.Count && row < fit.BountyRows; i++)
        {
            BountyContractView c = contracts[i];
            if (c.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                continue;
            }

            RectangleF card = Rect(viewportWidth, fit.BountyRowTop(row), fit.BountyRowHeight(row));
            ColorRgba accent = c.IsReadyToClaim ? HudCardColors.Good : BountyTierPalette.For(c.Tier).Accent;
            HudPlate.Draw(spriteBatch, skin, in card, edge: accent);
            RectangleF track = new(card.X + Padding, card.Bottom - 10f, card.Width - (Padding * 2f), 4f);
            float ratio = c.RequiredCount > 0 ? Math.Clamp((float)c.CurrentCount / c.RequiredCount, 0f, 1f) : 0f;
            skin.DrawFill(spriteBatch, in track, HudCardColors.Track);
            skin.DrawFill(spriteBatch, track with { Width = MathF.Round(track.Width * ratio) }, accent);
            row++;
        }

        // The word that the contract waits sits on its own plate under the last card.
        if (fit.WaitsShown)
        {
            RectangleF waits = HudColumnLayout.GetCardRect(viewportWidth, fit.WaitsTop, WaitsHeight);
            HudPlate.Draw(spriteBatch, skin, in waits);
        }
    }

    /// <summary>Draws the tracker title and active contract progress in the text pass.</summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        HudColumnFit fit,
        int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(world);

        IReadOnlyList<BountyContractView> contracts = world.BountyBoard.Contracts;
        float x = Rect(viewportWidth, fit.BountyTop).X;
        int row = 0;

        for (int i = 0; i < contracts.Count && row < fit.BountyRows; i++)
        {
            BountyContractView c = contracts[i];
            if (c.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                continue;
            }

            BountyTierStyle style = BountyTierPalette.For(c.Tier);
            float ry = fit.BountyRowTop(row);
            string header = _header.Format("bounty.tracker_header", new TextArg("tier", BountyTextFormatter.GetTierName(c.Tier)));
            spriteBatch.DrawOutlinedString(font, header, new Vector2(x + Padding, ry + 6f), style.Accent, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);

            string countText = _rowCountsText[row];
            HudTwoLineText name = _rowNameLines[row];
            float countWidth = font.MeasureString(countText, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, name.First, new Vector2(x + Padding, ry + NameTop), NameWidth(countWidth), UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
            if (name.Lines > 1)
            {
                UiText.DrawTruncatedOutlinedString(spriteBatch, font, name.Second, new Vector2(x + Padding, ry + NameTop + NameLineHeight), Width - (Padding * 2f), UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
            }

            ColorRgba countCol = c.IsReadyToClaim ? HudCardColors.Good : HudCardColors.Brass;
            spriteBatch.DrawOutlinedString(font, countText, new Vector2(MathF.Floor(x + Width - Padding - countWidth), ry + NameTop), countCol, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
            row++;
        }

        if (fit.WaitsShown)
        {
            float top = fit.WaitsTop;
            _waitsLines.Fit(font, GameText.Get("bounty.waits"), Width - (Padding * 2f), UiMetrics.CaptionScale);
            spriteBatch.DrawOutlinedString(font, _waitsLines.First, new Vector2(x + Padding, top + 5f), UiPalette.TextMuted, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, _waitsLines.Second, new Vector2(x + Padding, top + 5f + NoteLineHeight), Width - (Padding * 2f), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    private static HudTwoLineText[] CreateLines()
    {
        HudTwoLineText[] lines = new HudTwoLineText[BountyBoardLayout.MaxSlots];
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i] = new HudTwoLineText();
        }

        return lines;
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
