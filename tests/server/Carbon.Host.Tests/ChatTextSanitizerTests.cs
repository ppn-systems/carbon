// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Chat line cleaning (ADR-058): length limit, control and format characters, whitespace, Unicode NFC.</summary>
public sealed class ChatTextSanitizerTests
{
    [Fact]
    public void TryClean_ControlAndFormatCharacters_AreStrippedAndWhitespaceCollapsed()
    {
        ChatTextSanitizer.TryClean("  hi\u0007 ‮there\r\n\tfriend​!  ", ChatLimits.MaxTextLength, out string clean).Should().BeTrue();

        clean.Should().Be("hi there friend!");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\u0000\u0001​\r\n")]
    public void TryClean_NothingPrintable_IsRefused(string? raw)
    {
        ChatTextSanitizer.TryClean(raw, ChatLimits.MaxTextLength, out string clean).Should().BeFalse();
        clean.Should().BeEmpty();
    }

    [Fact]
    public void TryClean_AtTheLimit_IsAccepted_AndOneOver_IsRefused()
    {
        string atLimit = new('a', ChatLimits.MaxTextLength);

        ChatTextSanitizer.TryClean(atLimit, ChatLimits.MaxTextLength, out string clean).Should().BeTrue();
        clean.Should().HaveLength(160);
        ChatTextSanitizer.TryClean(atLimit + "b", ChatLimits.MaxTextLength, out _).Should().BeFalse();
    }

    [Fact]
    public void TryClean_VietnameseWithCombiningMarks_IsNormalizedToPrecomposedLetters()
    {
        // "Việt" typed as base letters plus combining marks (e + U+0323 + U+0302).
        string decomposed = "Việt Nam";

        ChatTextSanitizer.TryClean(decomposed, ChatLimits.MaxTextLength, out string clean).Should().BeTrue();

        clean.Should().Be("Việt Nam");
        clean.Should().HaveLength(8);
    }

    [Fact]
    public void TryClean_LoneSurrogate_IsDropped_AndPairsAreKept()
    {
        ChatTextSanitizer.TryClean("a\uD800b😀", ChatLimits.MaxTextLength, out string clean).Should().BeTrue();

        clean.Should().Be("ab😀");
    }

    [Theory]
    [InlineData("Bob", true)]
    [InlineData("  Bob_2 ", true)]
    [InlineData("", false)]
    [InlineData("Bob Smith", false)]
    [InlineData("Bob!", false)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", false)]
    public void TryCleanName_AcceptsOnlyCharacterNames(string raw, bool expected) =>
        ChatTextSanitizer.TryCleanName(raw, ChatLimits.MaxNameLength, out _).Should().Be(expected);
}
