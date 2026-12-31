// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Activities.Bounties.Rendering;

/// <summary>The reward of the chosen contract as what it is: one of three, gold or diamonds or a ticket.</summary>
internal sealed class BountyRewardRow
{
    private const float IconGap = 4f;
    private const float WordGap = 10f;

    private readonly BountyRewardText _reward = new();

    public void DrawGeometry(in HudWindowFrame f, BountyContractView c, in RectangleF row)
    {
        Span<float> at = stackalloc float[3];
        this.Measure(in f, c, in row, at, out _);
        float middle = row.Y + (row.Height * 0.5f);
        float half = BountyRewardIcons.Side * 0.5f;
        BountyRewardIcons.Coin(f.Geometry, new Vector2(at[0] + half, middle), dimmed: false);
        BountyRewardIcons.Diamond(f.Geometry, new Vector2(at[1] + half, middle), dimmed: false);
        BountyRewardIcons.Ticket(f.Geometry, new Vector2(at[2] + half, middle), dimmed: false);
    }

    public void DrawText(in HudWindowFrame f, BountyContractView c, in RectangleF caption, in RectangleF row)
    {
        UiText.DrawCenteredTruncatedText(
            f.SpriteBatch, f.Font, GameText.Get("bounty.one_of_three"), in caption, caption.Width, UiPalette.TextMuted, UiPalette.TextOutline,
            UiMetrics.CaptionScale);
        Span<float> at = stackalloc float[3];
        this.Measure(in f, c, in row, at, out float wordWidth);
        float y = MathF.Floor(row.Y + ((row.Height - (f.Font.LineHeight * UiMetrics.BodyScale)) * 0.5f));
        float text = BountyRewardIcons.Side + IconGap;
        Write(in f, _reward.Gold(in c), at[0] + text, y, UiPalette.GoldText);
        Write(in f, _reward.Diamonds(in c), at[1] + text, y, UiPalette.DiamondText);
        Write(in f, _reward.Ticket(in c), at[2] + text, y, UiPalette.TextWarm);
        string or = GameText.Get("bounty.or");
        Write(in f, or, at[1] - WordGap - wordWidth, y, UiPalette.TextMuted);
        Write(in f, or, at[2] - WordGap - wordWidth, y, UiPalette.TextMuted);
    }

    private static void Write(in HudWindowFrame f, string text, float x, float y, ColorRgba color) =>
        f.SpriteBatch.DrawOutlinedString(f.Font, text, new Vector2(MathF.Floor(x), y), color, UiPalette.TextOutline, UiMetrics.BodyScale);

    private static float Width(in HudWindowFrame f, string text) =>
        f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;

    // Where each icon starts, the three with their words between centred on the line.
    private void Measure(in HudWindowFrame f, BountyContractView c, in RectangleF row, Span<float> at, out float wordWidth)
    {
        float icon = BountyRewardIcons.Side + IconGap;
        float gold = icon + Width(in f, _reward.Gold(in c));
        float diamonds = icon + Width(in f, _reward.Diamonds(in c));
        float ticket = icon + Width(in f, _reward.Ticket(in c));
        wordWidth = Width(in f, GameText.Get("bounty.or"));
        float between = wordWidth + (WordGap * 2f);
        at[0] = MathF.Floor(row.Center.X - ((gold + diamonds + ticket + (between * 2f)) * 0.5f));
        at[1] = MathF.Floor(at[0] + gold + between);
        at[2] = MathF.Floor(at[1] + diamonds + between);
    }
}
