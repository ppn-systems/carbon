// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Desktop.Hud.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The letters of the typed line: composing, the limit, deleting by grapheme.</summary>
public sealed class ChatDraftTests
{
    [Fact]
    public void Append_VietnameseCombiningMarks_ComposeIntoPrecomposedLetters()
    {
        ChatDraft draft = new();

        Type(draft, "Vie\u0323\u0302t");

        draft.Text.Should().Be("Vi\u1EC7t");
    }

    [Fact]
    public void Append_IgnoresControlCharacters_AndStopsAtTheLimit()
    {
        ChatDraft draft = new();
        draft.Append('\r').Should().BeFalse();
        draft.Append('\u0008').Should().BeFalse();

        Type(draft, new string('x', ChatLimits.MaxTextLength + 10));

        draft.Text.Should().HaveLength(ChatLimits.MaxTextLength);
        draft.LettersLeft.Should().Be(0);
    }

    [Fact]
    public void RemoveLast_RemovesAWholeLetterWithItsMarks_OrASurrogatePair()
    {
        ChatDraft draft = new();
        Type(draft, "ab\uD83D\uDE00");

        draft.RemoveLast().Should().BeTrue();
        draft.Text.Should().Be("ab");
        draft.RemoveLast().Should().BeTrue();
        draft.Text.Should().Be("a");
        draft.RemoveLast().Should().BeTrue();
        draft.RemoveLast().Should().BeFalse();
    }

    [Fact]
    public void Replace_CutsAtTheLimit_WhileRestoreKeepsTheLineAsItWas()
    {
        ChatDraft draft = new();
        string tooLong = new('x', ChatLimits.MaxTextLength + 3);

        draft.Replace(tooLong);
        draft.Text.Should().HaveLength(ChatLimits.MaxTextLength);
        draft.Restore(tooLong);

        draft.Text.Should().Be(tooLong);
        draft.LettersLeft.Should().Be(-3);
        draft.Clear();
        draft.LettersLeft.Should().BeNull();
    }

    private static void Type(ChatDraft draft, string text)
    {
        foreach (char c in text)
        {
            _ = draft.Append(c);
        }
    }
}
