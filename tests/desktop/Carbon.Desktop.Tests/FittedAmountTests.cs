// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An amount is written whole while its room holds it, else compact, in the language's own separators (ADR-188).</summary>
[Collection(GameTextGroup.Name)]
public sealed class FittedAmountTests : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;
    private readonly BitmapFont _font = UnevenFont.Create();

    public void Dispose()
    {
        GameText.Current = _previous;
        _font.Dispose();
    }

    [Theory]
    [InlineData("en", "SM 12,345,678", "SM 12.3M")]
    [InlineData("vi", "SM 12.345.678", "SM 12,3M")]
    public void Power_IsWholeWhileItFits_ElseCompact(string language, string whole, string compact)
    {
        Speak(language);
        float needed = _font.MeasureString(whole, scale: 1f).Width;
        FittedAmount power = new("hud.power_short", "power");

        power.Get(12_345_678UL, needed + 50f, _font, 1f).Should().Be(whole);
        power.Get(12_345_678UL, needed, _font, 1f).Should().Be(whole, "exact but tight still fits");
        power.Get(12_345_678UL, needed - 0.5f, _font, 1f).Should().Be(compact);
    }

    [Fact]
    public void TheLine_IsMadeAgain_WhenTheRoomOrTheScaleChanges()
    {
        Speak("en");
        FittedAmount power = new("hud.power_short", "power");
        string first = power.Get(12_345_678UL, 500f, _font, 1f);

        power.Get(12_345_678UL, 500f, _font, 1f).Should().BeSameAs(first);
        power.Get(12_345_678UL, 500f, _font, 10f).Should().Be("SM 12.3M");
        power.Get(12_345_678UL, 40f, _font, 1f).Should().Be("SM 12.3M");
    }

    [Fact]
    public void ALineAlreadyMade_AllocatesNothing()
    {
        Speak("en");
        FittedAmount power = new("hud.power_short", "power");

        AllocationResult result = AllocationProbe.Measure(200, 10, _ => power.Get(12_345_678UL, 500f, _font, 1f));

        result.Bytes.Should().Be(0);
    }

    private static void Speak(string language)
    {
        Localizer localizer = EnglishText.Create();
        localizer.SetLanguage(language).Should().BeTrue();
        GameText.Current = localizer;
    }
}
