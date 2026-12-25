// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud;
using Carbon.Desktop.Ui.Skin;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;

namespace Carbon.Desktop.Tests;

/// <summary>Toasts: a tone picks the colours, repeats collapse into one toast with a count, and warnings stay longer.</summary>
public sealed class ToastFeedTests
{
    [Fact]
    public void Push_SameLineTwice_CollapsesIntoOneToastWithACount()
    {
        ToastFeedWidget toasts = new();
        toasts.Push("Not enough Stamina!", NoticeTone.Warning);
        toasts.Step(1f);
        toasts.Push("Not enough Stamina!", NoticeTone.Warning);
        toasts.Push("Not enough Stamina!", NoticeTone.Warning);

        toasts.Count.Should().Be(1, "a repeat bumps the toast on screen instead of stacking copies");
        toasts.DisplayText(0).Should().Be("Not enough Stamina! ×3");
        toasts.RemainingSeconds(0).Should().Be(ToastFeedWidget.LifetimeFor("Not enough Stamina!", NoticeTone.Warning), "a repeat restarts the time");
    }

    [Fact]
    public void Push_SameLineOtherTone_IsASeparateToast()
    {
        ToastFeedWidget toasts = new();
        toasts.Push("Done", NoticeTone.Success);
        toasts.Push("Done", NoticeTone.Info);
        toasts.Count.Should().Be(2);
    }

    [Fact]
    public void Push_MoreThanTheCap_DropsTheOldest()
    {
        ToastFeedWidget toasts = new();
        for (int i = 0; i < ToastFeedWidget.MaxToasts + 2; i++)
        {
            toasts.Push($"line {i}");
        }

        toasts.Count.Should().Be(ToastFeedWidget.MaxToasts);
        toasts.DisplayText(0).Should().Be("line 2");
    }

    [Theory]
    [InlineData(NoticeTone.Warning)]
    [InlineData(NoticeTone.Error)]
    public void Push_GainsAfterAWarning_LeaveItItsFullTime(NoticeTone tone)
    {
        ToastFeedWidget toasts = new();
        toasts.Push("Your bag is full", tone);
        for (int i = 0; i < ToastFeedWidget.MaxToasts + 2; i++)
        {
            toasts.Push($"+1 item {i}", NoticeTone.Success);
        }

        toasts.Count.Should().Be(ToastFeedWidget.MaxToasts);
        toasts.DisplayText(0).Should().Be("Your bag is full");
        toasts.RemainingSeconds(0).Should().Be(ToastFeedWidget.LifetimeFor("Your bag is full", tone));
    }

    [Fact]
    public void NewToast_SlidesInFromTheRight_AndFadesOutAtItsEnd()
    {
        ToastFeedWidget toasts = new();
        toasts.Push("Saved");
        toasts.SlideX(0).Should().Be(ToastFeedWidget.SlideInPixels);
        toasts.Opacity(0).Should().Be(0f);

        toasts.Step(ToastFeedWidget.EnterSeconds);
        toasts.SlideX(0).Should().Be(0f);
        toasts.Opacity(0).Should().Be(1f);

        toasts.Step(toasts.RemainingSeconds(0) - (ToastFeedWidget.LeaveSeconds * 0.5f));
        toasts.Opacity(0).Should().BeInRange(0.01f, 0.99f);
    }

    [Fact]
    public void RemovedToast_TheOthersCloseTheGap()
    {
        ToastFeedWidget toasts = new();
        toasts.Push("a", NoticeTone.Info);
        toasts.Push("a much longer line that stays longer than the first one", NoticeTone.Info);
        toasts.Step(1f);

        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(GameText.Current.Locales[0]));
        toasts.Arrange(font);
        float second = toasts.ShownTop(1);

        toasts.Step(toasts.RemainingSeconds(0) + 0.001f);
        toasts.Arrange(font);

        toasts.Count.Should().Be(1);
        toasts.ShownTop(0).Should().Be(second, "it has not moved yet");
        toasts.Step(ToastFeedWidget.EnterSeconds * 0.5f);
        toasts.ShownTop(0).Should().BeInRange(0.01f, second - 0.01f);
        toasts.Step(ToastFeedWidget.EnterSeconds);
        toasts.ShownTop(0).Should().Be(0f);
    }

    [Fact]
    public void Repeat_PulsesOnce_AndReduceMotionOnlyFades()
    {
        ToastFeedWidget toasts = new();
        toasts.Push("Saved");
        toasts.Step(1f);
        toasts.Push("Saved");
        toasts.Step(ToastFeedWidget.EnterSeconds * 0.5f);
        toasts.Pulse(0).Should().BeApproximately(1f + ToastFeedWidget.PulseScale, 0.001f);
        toasts.Step(ToastFeedWidget.EnterSeconds);
        toasts.Pulse(0).Should().Be(1f);

        ToastFeedWidget still = new() { ReduceMotion = true };
        still.Push("Saved");
        still.Push("Saved");
        still.SlideX(0).Should().Be(0f);
        still.Pulse(0).Should().Be(1f);
    }

    [Fact]
    public void LifetimeFor_WarningsAndLongLines_StayLonger()
    {
        ToastFeedWidget.LifetimeFor("Saved", NoticeTone.Warning).Should().BeGreaterThan(ToastFeedWidget.LifetimeFor("Saved", NoticeTone.Info));
        ToastFeedWidget.LifetimeFor(new string('a', 60), NoticeTone.Info).Should().BeGreaterThan(ToastFeedWidget.LifetimeFor("a", NoticeTone.Info));
    }

    [Fact]
    public void TextFor_ToneNotText_PicksTheColour()
    {
        ToastFeedWidget.TextFor(NoticeTone.Success).Should().Be(UiPalette.SuccessText);
        ToastFeedWidget.TextFor(NoticeTone.Error).Should().Be(UiPalette.DangerText);
        ToastFeedWidget.TextFor(NoticeTone.Warning).Should().Be(UiPalette.TextWarm);
        ToastFeedWidget.TextFor(NoticeTone.Info).Should().Be(UiPalette.TextPrimary, "an info line that starts with '+' is not green any more");
        ToastFeedWidget.EdgeFor(NoticeTone.Error).Should().Be(new Carbon.Graphics.Batching.Common.ColorRgba(188, 76, 82, 255));
    }
}
