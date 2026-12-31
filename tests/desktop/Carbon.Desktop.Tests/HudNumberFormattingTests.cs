// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Audit round 2, PERF-7: HUD numbers formatted into spans read exactly like the strings they replace.</summary>
public sealed class HudNumberFormattingTests
{
    [Theory]
    [InlineData(0L)]
    [InlineData(7L)]
    [InlineData(1_234L)]
    [InlineData(50_000L)]
    [InlineData(-9_876_543L)]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    public void WalletFormat_AnyBalance_MatchesInvariantN0(long value)
    {
        Span<char> buffer = stackalloc char[NumberText.MaxLength];

        string formatted = new(buffer[..NumberText.English.Quantity(value, buffer)]);

        formatted.Should().Be(value.ToString("N0", CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(0UL, "0")]
    [InlineData(999UL, "999")]
    [InlineData(1_000UL, "1K")]
    [InlineData(1_999_999UL, "1,9M")]
    [InlineData(2_000_000UL, "2M")]
    [InlineData(1_250_000_000UL, "1,2B")]
    [InlineData(ulong.MaxValue, "18.446.744T")]
    public void Compact_InAnyMarks_IsCutNeverRoundedUp(ulong value, string expected) =>
        new NumberText('.', ',').Compact(value).Should().Be(expected);

    [Theory]
    [InlineData(7.5, "7,5")]
    [InlineData(8.0, "8")]
    [InlineData(1234.25, "1.234,3")]
    [InlineData(-0.0001, "0")]
    public void Fraction_HasNoTail(double value, string expected) => new NumberText('.', ',').Fraction(value, 1).Should().Be(expected);

    [Fact]
    public void WalletFormat_SteadyState_AllocatesNothing()
    {
        NumberText numbers = new('.', ',');
        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, i =>
        {
            Span<char> buffer = stackalloc char[NumberText.MaxLength];
            _ = numbers.Quantity(1_234_567L + i, buffer);
            _ = numbers.Compact(1_234_567UL + (ulong)i, buffer);
            _ = numbers.Fraction(i / 8d, 2, buffer);
        });

        window.Bytes.Should().Be(0, $"the wallet and the vitals are drawn every frame ({window})");
    }
}
