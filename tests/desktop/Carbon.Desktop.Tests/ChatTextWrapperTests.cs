// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Rendering.Hud.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Long chat lines wrap inside the panel and never overflow it (ADR-058).</summary>
public sealed class ChatTextWrapperTests
{
    private const float CharWidth = 7f;

    private static readonly ChatTextMeasure s_mono = static text => text.Length * CharWidth;

    [Fact]
    public void Wrap_BreaksAtSpaces_AndEveryRowFits()
    {
        const string text = "the quick brown fox jumps over the lazy dog again and again";
        List<(int Start, int Length)> rows = [];

        int added = ChatTextWrapper.Wrap(text, 20 * CharWidth, s_mono, rows);

        added.Should().Be(rows.Count).And.BeGreaterThan(1);
        rows.Should().OnlyContain(r => r.Length * CharWidth <= 20 * CharWidth);
        string.Join(" ", rows.Select(r => text.Substring(r.Start, r.Length))).Should().Be(text);
        rows.Should().OnlyContain(r => !text.Substring(r.Start, r.Length).StartsWith(' ') && !text.Substring(r.Start, r.Length).EndsWith(' '));
    }

    [Fact]
    public void Wrap_WordLongerThanARow_IsCutInsideTheWord()
    {
        string text = "see " + new string('w', 75) + " end";
        List<(int Start, int Length)> rows = [];

        _ = ChatTextWrapper.Wrap(text, 30 * CharWidth, s_mono, rows);

        rows.Should().OnlyContain(r => r.Length <= 30);
        string.Concat(rows.Select(r => text.Substring(r.Start, r.Length))).Replace(" ", string.Empty, StringComparison.Ordinal)
            .Should().Be(text.Replace(" ", string.Empty, StringComparison.Ordinal), "nothing is lost");
    }

    [Fact]
    public void Wrap_ShortPrefixBeforeAnOverlongWord_FillsTheRowInsteadOfLeavingItHalfEmpty()
    {
        string text = "Dax: " + new string('o', 50);
        List<(int Start, int Length)> rows = [];

        _ = ChatTextWrapper.Wrap(text, 20 * CharWidth, s_mono, rows);

        rows[0].Should().Be((0, 20));
        rows.Should().HaveCount(3);
    }

    [Fact]
    public void Wrap_NeverSplitsASurrogatePair()
    {
        string text = string.Concat(Enumerable.Repeat("a😀", 20));
        List<(int Start, int Length)> rows = [];

        _ = ChatTextWrapper.Wrap(text, 4 * CharWidth, s_mono, rows);

        rows.Should().OnlyContain(r => !char.IsLowSurrogate(text[r.Start]) && !char.IsHighSurrogate(text[r.Start + r.Length - 1]));
    }

    [Fact]
    public void Wrap_ShortOrEmptyText_IsOneRow()
    {
        List<(int Start, int Length)> rows = [];

        ChatTextWrapper.Wrap("hi", 100f, s_mono, rows).Should().Be(1);
        ChatTextWrapper.Wrap(string.Empty, 100f, s_mono, rows).Should().Be(1);
        rows.Should().Equal((0, 2), (0, 0));
    }
}
