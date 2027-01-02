// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Activities.Bounties.Rendering;

/// <summary>
/// The reward of the chosen contract (ADR-224): the sure gold, then what may come with it — diamonds, a ticket and minutes
/// off a skill in training.
/// </summary>
internal sealed class BountyRewardRow
{
    private const float IconGap = 4f;
    private const float ItemGap = 20f;

    private readonly BountyRewardText _reward = new();

    public void DrawGeometry(in WindowFrame f, BountyContractView c, in RectangleF panel)
    {
        RectangleF sure = BountyBoardLayout.SureReward(in panel);
        BountyRewardIcons.Coin(f.Geometry, IconAt(this.SureX(in f, c, in sure), in sure), dimmed: false);
        RectangleF extras = BountyBoardLayout.Reward(in panel);
        Span<float> at = stackalloc float[3];
        this.Measure(in f, c, in extras, at);
        BountyRewardIcons.Diamond(f.Geometry, IconAt(at[0], in extras), dimmed: false);
        BountyRewardIcons.Ticket(f.Geometry, IconAt(at[1], in extras), dimmed: false);
        BountyRewardIcons.Hourglass(f.Geometry, IconAt(at[2], in extras), dimmed: false);
    }

    public void DrawText(in WindowFrame f, BountyContractView c, in RectangleF panel)
    {
        float text = BountyRewardIcons.Side + IconGap;
        RectangleF sure = BountyBoardLayout.SureReward(in panel);
        Write(in f, _reward.Gold(in c), this.SureX(in f, c, in sure) + text, in sure, UiPalette.GoldText);

        Centered(in f, GameText.Get("bounty.may_also_bring"), BountyBoardLayout.RewardCaption(in panel));
        RectangleF extras = BountyBoardLayout.Reward(in panel);
        Span<float> at = stackalloc float[3];
        this.Measure(in f, c, in extras, at);
        Write(in f, _reward.Diamonds(in c), at[0] + text, in extras, UiPalette.DiamondText);
        Write(in f, _reward.Ticket(in c), at[1] + text, in extras, UiPalette.TextWarm);
        Write(in f, _reward.Minutes(in c), at[2] + text, in extras, UiPalette.TextPrimary);
        Centered(in f, GameText.Get("bounty.lesson_note"), BountyBoardLayout.LessonNote(in panel));
    }

    private static void Centered(in WindowFrame f, string text, RectangleF line) =>
        UiText.DrawCenteredTruncatedText(
            f.SpriteBatch, f.Font, text, in line, line.Width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);

    private static void Write(in WindowFrame f, string text, float x, in RectangleF row, ColorRgba color)
    {
        float y = MathF.Floor(row.Y + ((row.Height - (f.Font.LineHeight * UiMetrics.BodyScale)) * 0.5f));
        f.SpriteBatch.DrawOutlinedString(f.Font, text, new Vector2(MathF.Floor(x), y), color, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private static Vector2 IconAt(float x, in RectangleF row) => new(x + (BountyRewardIcons.Side * 0.5f), row.Y + (row.Height * 0.5f));

    private static float ItemWidth(in WindowFrame f, string text) =>
        BountyRewardIcons.Side + IconGap + f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;

    private float SureX(in WindowFrame f, BountyContractView c, in RectangleF row) =>
        MathF.Floor(row.Center.X - (ItemWidth(in f, _reward.Gold(in c)) * 0.5f));

    // Where each icon of what may come starts, the three centred on the line.
    private void Measure(in WindowFrame f, BountyContractView c, in RectangleF row, Span<float> at)
    {
        float diamonds = ItemWidth(in f, _reward.Diamonds(in c));
        float ticket = ItemWidth(in f, _reward.Ticket(in c));
        float minutes = ItemWidth(in f, _reward.Minutes(in c));
        at[0] = MathF.Floor(row.Center.X - ((diamonds + ticket + minutes + (ItemGap * 2f)) * 0.5f));
        at[1] = MathF.Floor(at[0] + diamonds + ItemGap);
        at[2] = MathF.Floor(at[1] + ticket + ItemGap);
    }
}
