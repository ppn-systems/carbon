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
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Compact HUD tracker displaying the player's active daily bounty contract with tier accent and progress bar (ADR-077).
/// </summary>
internal sealed class BountyTrackerWidget
{
    private const float Width = HudColumnLayout.ColumnWidth;
    private const float CardH = 54f;
    private const float CardGap = HudColumnLayout.Gap;
    private const float Padding = 10f;
    private const float ExpiryHeight = 38f;
    private const float ExpiryLineHeight = 15f;

    private readonly CachedText _header = new();
    private readonly CachedText _readyLabel = new();
    private readonly BountyExpiryText _expiry = new();
    private readonly HudTwoLineText _expiryLines = new();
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
        HudColumnLayout.GetCardRect(viewportWidth, top + (row * (CardH + CardGap)), CardH);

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

            RectangleF card = Rect(viewportWidth, topY, row);
            ColorRgba accent = c.IsReadyToClaim ? HudCardColors.Good : BountyTierPalette.For(c.Tier).Accent;
            HudPlate.Draw(spriteBatch, skin, in card, edge: accent);
            RectangleF track = new(card.X + Padding, card.Bottom - 10f, card.Width - (Padding * 2f), 4f);
            float ratio = c.RequiredCount > 0 ? Math.Clamp((float)c.CurrentCount / c.RequiredCount, 0f, 1f) : 0f;
            skin.DrawFill(spriteBatch, in track, HudCardColors.Track);
            skin.DrawFill(spriteBatch, track with { Width = MathF.Round(track.Width * ratio) }, accent);
            row++;
        }

        // The claim's deadline sits on its own plate under the last card.
        if (row > 0 && world.AuthoritativeTimeHour is not null)
        {
            RectangleF deadline = HudColumnLayout.GetCardRect(viewportWidth, topY + (row * (CardH + CardGap)), ExpiryHeight);
            HudPlate.Draw(spriteBatch, skin, in deadline);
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
        float x = Rect(viewportWidth, topY, 0).X;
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
            spriteBatch.DrawOutlinedString(font, header, new Vector2(x + Padding, ry + 6f), style.Accent, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);

            (string targetText, string countText) = this.GetOrFormatRow(row, world, in c, langVersion, itemCount, monsterCount);
            spriteBatch.DrawOutlinedString(font, targetText, new Vector2(x + Padding, ry + 23f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.BodyScale);

            float countWidth = font.MeasureString(countText, Carbon.Graphics.Fonts.Layout.TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            ColorRgba countCol = c.IsReadyToClaim ? HudCardColors.Good : HudCardColors.Brass;
            spriteBatch.DrawOutlinedString(font, countText, new Vector2(MathF.Floor(x + Width - Padding - countWidth), ry + 23f), countCol, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
            row++;
        }

        if (row > 0 && world.AuthoritativeTimeHour is float hour)
        {
            float top = topY + (row * (CardH + CardGap));
            _expiryLines.Fit(font, _expiry.For(hour), Width - (Padding * 2f), UiMetrics.CaptionScale);
            spriteBatch.DrawOutlinedString(font, _expiryLines.First, new Vector2(x + Padding, top + 5f), UiPalette.TextMuted, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _expiryLines.Second, new Vector2(x + Padding, top + 5f + ExpiryLineHeight), Width - (Padding * 2f), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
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
