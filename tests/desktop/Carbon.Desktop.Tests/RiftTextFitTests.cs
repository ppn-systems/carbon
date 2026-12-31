// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The words of the rift window's first page and of the offer for one are whole in both languages (ADR-189).</summary>
[Collection(GameTextGroup.Name)]
public sealed class RiftTextFitTests : IDisposable
{
    private readonly string _language = GameText.Current.Language;

    public void Dispose() => _ = GameText.Current.SetLanguage(_language);

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryLine_FitsItsPlace(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = PriceLineFitTests.Bake(code);
            RectangleF panel = RiftWindowLayout.Panel(1280, 720);
            float inside = panel.Width - (UiMetrics.WindowInset * 2f);

            void Fits(string text, float width, float scale) =>
                (font.MeasureString(text).Width * scale).Should().BeLessThanOrEqualTo(width, $"'{text}' is drawn whole");

            Fits(GameText.Get("rift.how"), inside, UiMetrics.CaptionScale);
            Fits(GameText.Get("rift.error.not_leader"), inside, UiMetrics.CaptionScale);
            Fits(GameText.Get("rift.company.alone"), (inside * 0.5f) - UiMetrics.CardInset, UiMetrics.BodyScale);
            Fits(GameText.Get("rift.prize.paid"), 108f - UiMetrics.Space4, UiMetrics.CaptionScale);
            RectangleF prize = RiftWindowLayout.Prize(in panel);
            Fits(GameText.Get("rift.prize.first"), prize.Width - 108f - UiMetrics.CardInset, UiMetrics.CaptionScale);
            RectangleF column = RiftWindowLayout.Waiting(in panel, 0);
            Fits(GameText.Format("rift.ahead.rooms", new TextArg("count", RiftRules.MonsterRooms)), column.Width, UiMetrics.BodyScale);
            Fits(GameText.Get("rift.ahead.boss"), column.Width, UiMetrics.BodyScale);
            Fits(GameText.Format("rift.ahead.clock", new TextArg("minutes", RiftRules.ClockMinutes)), column.Width, UiMetrics.BodyScale);
            RectangleF button = RiftWindowLayout.Agree(in panel);
            Fits(GameText.Get("rift.enter"), button.Width - UiMetrics.Space4, UiMetrics.BodyScale);
            Fits(GameText.Get("rift.later"), button.Width - UiMetrics.Space4, UiMetrics.BodyScale);

            RectangleF rule = RiftWindowLayout.AloneRule(in panel, 0);
            float ruleWidth = rule.Width - (UiMetrics.CardInset * 2f);
            for (RiftModifier modifier = RiftModifier.Volatile; modifier <= RiftModifier.Swarming; modifier++)
            {
                Fits(RiftText.Name(modifier), ruleWidth, UiMetrics.TitleScale);
                float wrapped = font.MeasureString(RiftText.Description(modifier), ruleWidth, wordWrap: true, UiMetrics.BodyScale).Height;
                wrapped.Should().BeLessThanOrEqualTo(rule.Height - 68f, "the description stays in its card");
            }
        }
        finally
        {
            GameText.Current = previous;
        }
    }
}
