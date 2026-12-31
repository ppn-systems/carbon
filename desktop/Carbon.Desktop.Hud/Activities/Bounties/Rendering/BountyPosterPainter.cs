// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Activities.Bounties.Rendering;

/// <summary>
/// One poster of the wall: a pin, the sign of its rank, the rank's name, what may be paid, and how far a taken contract
/// is. One painter per poster.
/// </summary>
internal sealed class BountyPosterPainter
{
    private const float SignCell = 4f;
    private const float SignMiddle = 48f;
    private const float NameTop = 82f;
    private const float RuleTop = 104f;
    private const float RowsTop = 112f;
    private const float RowH = 22f;
    private const float IconLeft = 14f;
    private const float TextLeft = 40f;
    private const float StatusTop = 184f;

    private static readonly ColorRgba s_hover = new(255, 255, 255, 12);
    private static readonly ColorRgba s_chosen = new(255, 255, 255, 16);
    private static readonly ColorRgba s_rule = new(255, 255, 255, 28);
    private static readonly ColorRgba s_pin = new(214, 190, 140, 255);
    private static readonly ColorRgba s_dim = new(92, 100, 116, 255);

    private readonly BountyRewardText _reward = new();

    /// <summary>An offer that cannot be taken is dimmed.</summary>
    public static bool Dimmed(in BountyPage page, BountyContractView c) =>
        c.State == BountySlotState.Available && (page.Board.HasActiveContract || page.Board.RemainingDailyTurns <= 0);

    public static void DrawSkin(in HudWindowFrame f, in BountyPage page, BountyContractView c, in RectangleF poster, bool chosen)
    {
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, in poster);
        if (chosen || (f.Mouse is { } point && poster.Contains(point)))
        {
            f.Skin.DrawFill(f.SpriteBatch, in poster, chosen ? s_chosen : s_hover);
        }

        ColorRgba accent = Accent(in page, c);
        f.Skin.DrawFill(f.SpriteBatch, new RectangleF(poster.X + IconLeft, poster.Y + RuleTop, poster.Width - (IconLeft * 2f), 1f), s_rule);
        if (chosen)
        {
            f.Skin.DrawOutline(f.SpriteBatch, in poster, accent);
            f.Skin.DrawOutline(f.SpriteBatch, new RectangleF(poster.X + 1f, poster.Y + 1f, poster.Width - 2f, poster.Height - 2f), accent);
        }
    }

    public static void DrawGeometry(in HudWindowFrame f, in BountyPage page, BountyContractView c, in RectangleF poster)
    {
        bool dimmed = Dimmed(in page, c);
        float middle = poster.Center.X;
        f.Geometry.FillRectangle(new RectangleF(middle - 4f, poster.Y + 4f, 8f, 8f), dimmed ? s_dim : s_pin);
        f.Geometry.FillRectangle(new RectangleF(middle - 2f, poster.Y + 6f, 4f, 4f), dimmed ? s_rule : Accent(in page, c));
        BountyRankSign.Draw(f.Geometry, c.Tier, new Vector2(middle, poster.Y + SignMiddle), SignCell, Accent(in page, c));
        float x = poster.X + IconLeft + (BountyRewardIcons.Side * 0.5f);
        float y = poster.Y + RowsTop + (RowH * 0.5f);
        BountyRewardIcons.Coin(f.Geometry, new Vector2(x, y), dimmed);
        BountyRewardIcons.Diamond(f.Geometry, new Vector2(x, y + RowH), dimmed);
        BountyRewardIcons.Ticket(f.Geometry, new Vector2(x, y + (RowH * 2f)), dimmed);
    }

    public void DrawText(in HudWindowFrame f, in BountyPage page, BountyContractView c, in RectangleF poster)
    {
        bool dimmed = Dimmed(in page, c);
        RectangleF name = new(poster.X + 4f, poster.Y + NameTop, poster.Width - 8f, 18f);
        UiText.DrawCenteredTruncatedText(
            f.SpriteBatch, f.Font, BountyTextFormatter.GetTierName(c.Tier), in name, name.Width, Accent(in page, c), UiPalette.TextOutline, UiMetrics.CaptionScale);
        this.Line(in f, in poster, 0, _reward.Gold(in c), dimmed ? UiPalette.TextMuted : UiPalette.GoldText);
        this.Line(in f, in poster, 1, _reward.Diamonds(in c), dimmed ? UiPalette.TextMuted : UiPalette.DiamondText);
        this.Line(in f, in poster, 2, _reward.Ticket(in c), dimmed ? UiPalette.TextMuted : UiPalette.TextWarm);
        if (c.State is BountySlotState.Accepted or BountySlotState.Completed)
        {
            RectangleF status = new(poster.X + 4f, poster.Y + StatusTop, poster.Width - 8f, 18f);
            UiText.DrawCenteredTruncatedText(
                f.SpriteBatch, f.Font, GameText.Get(c.IsReadyToClaim ? "bounty.status.ready" : "bounty.status.active"), in status, status.Width,
                c.IsReadyToClaim ? UiPalette.SuccessText : UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    private static ColorRgba Accent(in BountyPage page, BountyContractView c) => Dimmed(in page, c) ? s_dim : BountyTierPalette.For(c.Tier).Accent;

    private void Line(in HudWindowFrame f, in RectangleF poster, int row, string text, ColorRgba color)
    {
        float y = MathF.Floor(poster.Y + RowsTop + (row * RowH) + ((RowH - (f.Font.LineHeight * UiMetrics.CaptionScale)) * 0.5f));
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, text, new Vector2(poster.X + TextLeft, y), poster.Width - TextLeft - 4f, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }
}
