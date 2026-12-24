// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud;
using Carbon.Desktop.Ui.Skin;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Abstractions.Hud;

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
        ToastFeedWidget.BorderFor(NoticeTone.Error).Should().Be(UiPalette.DangerBorder);
    }
}
