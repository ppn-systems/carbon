// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Chat.Autocomplete;
using Carbon.Desktop.Hud.Chat.Input;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The caret of the chat line: every editing key at every kind of place. In a line, <c>|</c> is the caret.</summary>
public sealed class ChatCaretTests
{
    // A q with two marks: no single code point holds it, so it stays three.
    private const string Marked = "q\u0323\u0302";
    private const string Smile = "\uD83D\uDE00";

    [Theory]
    [InlineData("|", EditingKey.Backspace, false, "|")]
    [InlineData("|", EditingKey.Delete, false, "|")]
    [InlineData("|", EditingKey.Left, false, "|")]
    [InlineData("|", EditingKey.Right, false, "|")]
    [InlineData("|", EditingKey.Home, false, "|")]
    [InlineData("|", EditingKey.End, false, "|")]
    [InlineData("|", EditingKey.Left, true, "|")]
    [InlineData("|", EditingKey.Right, true, "|")]
    [InlineData("|ab cd", EditingKey.Backspace, false, "|ab cd")]
    [InlineData("|ab cd", EditingKey.Delete, false, "|b cd")]
    [InlineData("|ab cd", EditingKey.Left, false, "|ab cd")]
    [InlineData("|ab cd", EditingKey.Right, false, "a|b cd")]
    [InlineData("|ab cd", EditingKey.Home, false, "|ab cd")]
    [InlineData("|ab cd", EditingKey.End, false, "ab cd|")]
    [InlineData("|ab cd", EditingKey.Left, true, "|ab cd")]
    [InlineData("|ab cd", EditingKey.Right, true, "ab |cd")]
    [InlineData("ab  c|d ef", EditingKey.Backspace, false, "ab  |d ef")]
    [InlineData("ab  c|d ef", EditingKey.Delete, false, "ab  c| ef")]
    [InlineData("ab  c|d ef", EditingKey.Left, false, "ab  |cd ef")]
    [InlineData("ab  c|d ef", EditingKey.Right, false, "ab  cd| ef")]
    [InlineData("ab  c|d ef", EditingKey.Home, false, "|ab  cd ef")]
    [InlineData("ab  c|d ef", EditingKey.End, false, "ab  cd ef|")]
    [InlineData("ab  c|d ef", EditingKey.Left, true, "ab  |cd ef")]
    [InlineData("ab  |cd ef", EditingKey.Left, true, "|ab  cd ef")]
    [InlineData("ab  c|d ef", EditingKey.Right, true, "ab  cd |ef")]
    [InlineData("ab cd|", EditingKey.Backspace, false, "ab c|")]
    [InlineData("ab cd|", EditingKey.Delete, false, "ab cd|")]
    [InlineData("ab cd|", EditingKey.Left, false, "ab c|d")]
    [InlineData("ab cd|", EditingKey.Right, false, "ab cd|")]
    [InlineData("ab cd|", EditingKey.Home, false, "|ab cd")]
    [InlineData("ab cd|", EditingKey.End, false, "ab cd|")]
    [InlineData("ab cd|", EditingKey.Left, true, "ab |cd")]
    [InlineData("ab cd|", EditingKey.Right, true, "ab cd|")]
    [InlineData("a" + Marked + "|b", EditingKey.Backspace, false, "a|b")]
    [InlineData("a|" + Marked + "b", EditingKey.Delete, false, "a|b")]
    [InlineData("a" + Marked + "|b", EditingKey.Left, false, "a|" + Marked + "b")]
    [InlineData("a|" + Marked + "b", EditingKey.Right, false, "a" + Marked + "|b")]
    [InlineData("a" + Marked + "|b", EditingKey.Home, false, "|a" + Marked + "b")]
    [InlineData("a|" + Marked + "b", EditingKey.End, false, "a" + Marked + "b|")]
    [InlineData("a" + Smile + "|b", EditingKey.Backspace, false, "a|b")]
    [InlineData("a|" + Smile + "b", EditingKey.Delete, false, "a|b")]
    [InlineData("a" + Smile + "|b", EditingKey.Left, false, "a|" + Smile + "b")]
    [InlineData("a|" + Smile + "b", EditingKey.Right, false, "a" + Smile + "|b")]
    public void Press_EditingKey_EditsOrMovesByWholeLetters(string line, EditingKey key, bool control, string expected)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(expected);
        (ChatPanelState state, ChatDraft draft) = Open(line);

        bool changed = state.InputLine.Press(new EditingKeyPress(key, control));

        Show(draft).Should().Be(expected);
        changed.Should().Be(expected.Replace("|", string.Empty, StringComparison.Ordinal) != line.Replace("|", string.Empty, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(100, EditingKey.Backspace, -1, 99)]
    [InlineData(100, EditingKey.Delete, -1, 100)]
    [InlineData(100, EditingKey.Left, 0, 99)]
    [InlineData(100, EditingKey.Right, 0, 101)]
    [InlineData(100, EditingKey.Home, 0, 0)]
    [InlineData(100, EditingKey.End, 0, ChatLimits.MaxTextLength)]
    public void Press_EditingKey_OnAFullLine_EditsOrMovesAsOnAnyLine(int caret, EditingKey key, int grown, int expected)
    {
        string full = new('x', ChatLimits.MaxTextLength);
        (ChatPanelState state, ChatDraft draft) = Open(full.Insert(caret, "|"));

        _ = state.InputLine.Press(new EditingKeyPress(key));

        draft.Text.Should().HaveLength(ChatLimits.MaxTextLength + grown);
        draft.Caret.Should().Be(expected);
    }

    [Theory]
    [InlineData("|", 'x', "x|")]
    [InlineData("|bc", 'a', "a|bc")]
    [InlineData("a|c", 'b', "ab|c")]
    [InlineData("ab|", 'c', "abc|")]
    public void Insert_TypesAtTheCaret(string line, char typed, string expected)
    {
        (ChatPanelState state, ChatDraft draft) = Open(line);

        state.InputLine.Insert(typed).Should().BeTrue();

        Show(draft).Should().Be(expected);
    }

    [Theory]
    [InlineData("Vi|t", "e\u0323\u0302", "Vi\u1EC7|t")]
    [InlineData("Vi|t", "\u00EA\u0323", "Vi\u1EC7|t")]
    [InlineData("Vie|t", "\u0302\u0323", "Vi\u1EC7|t")]
    [InlineData("a|z", Smile, "a" + Smile + "|z")]
    public void Insert_InTheMiddle_ComposesAndLeavesTheCaretAfterTheLetter(string line, string typed, string expected)
    {
        ArgumentNullException.ThrowIfNull(typed);
        (ChatPanelState state, ChatDraft draft) = Open(line);

        foreach (char ch in typed)
        {
            _ = state.InputLine.Insert(ch);
        }

        Show(draft).Should().Be(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(ChatLimits.MaxTextLength)]
    public void Insert_IntoAFullLine_ChangesNothing(int caret)
    {
        string full = new('x', ChatLimits.MaxTextLength);
        (ChatPanelState state, ChatDraft draft) = Open(full.Insert(caret, "|"));

        state.InputLine.Insert('y').Should().BeFalse();
        state.InputLine.Insert(Smile[0]).Should().BeFalse();
        state.InputLine.Insert(Smile[1]).Should().BeFalse();

        Show(draft).Should().Be(full.Insert(caret, "|"));
    }

    [Fact]
    public void Insert_SurrogatePairWithRoomForOneHalf_TakesNeitherHalf()
    {
        string line = new('x', ChatLimits.MaxTextLength - 1);
        (ChatPanelState state, ChatDraft draft) = Open(line + "|");

        _ = state.InputLine.Insert(Smile[0]);
        _ = state.InputLine.Insert(Smile[1]);

        draft.Text.Should().Be(line);
    }

    [Theory]
    [InlineData("/tp Bo|b north", "Bobby", "/tp Bobby |north")]
    [InlineData("/tp |Bob north", "Alice", "/tp Alice |north")]
    [InlineData("/tp Bo|", "Bobby", "/tp Bobby |")]
    [InlineData("/tp Bo| north", "Bobby", "/tp Bobby |north")]
    [InlineData("/tp | north", "Bobby", "/tp Bobby |north")]
    [InlineData("/t|el Bob", "tell", "/tell |Bob")]
    [InlineData("/te|", "tell", "/tell |")]
    public void Apply_CompletionAtTheCaret_ReplacesTheWordAndKeepsTheRest(string line, string token, string expected)
    {
        ArgumentNullException.ThrowIfNull(line);
        (string text, int caret) = Split(line);

        (string completed, int after) = CommandCompletion.Apply(text, caret, new CommandSuggestion(token, token, string.Empty));

        completed.Insert(after, "|").Should().Be(expected);
    }

    [Fact]
    public void Complete_ALineThatNoLongerFits_ChangesNothing()
    {
        string full = "/n Bo " + new string('x', ChatLimits.MaxTextLength - 3);
        (ChatPanelState state, ChatDraft draft) = Open("/n Bo|" + full[5..]);
        (string line, int caret) = CommandCompletion.Apply(draft.Text, draft.Caret, new CommandSuggestion("Bobby", "Bobby", string.Empty));

        state.InputLine.Complete(line, caret);

        Show(draft).Should().Be("/n Bo|" + full[5..]);
    }

    [Theory]
    [InlineData("history")]
    [InlineData("slash")]
    [InlineData("refused")]
    public void TextPutInTheLine_LeavesTheCaretAtTheEnd(string way)
    {
        ChatPanelState state = new();
        switch (way)
        {
            case "history":
                state.BeginTyping();
                _ = state.InputLine.Insert('a');
                _ = state.InputLine.Press(new EditingKeyPress(EditingKey.Home));
                state.InputLine.Replace("recalled");
                break;
            case "slash":
                state.BeginCommandTyping();
                break;
            default:
                state.RestoreInput("not sent");
                break;
        }

        state.Draft.Caret.Should().Be(state.Draft.Text.Length);
    }

    [Theory]
    [InlineData(Key.Left, EditingKey.Left)]
    [InlineData(Key.Right, EditingKey.Right)]
    [InlineData(Key.Home, EditingKey.Home)]
    [InlineData(Key.End, EditingKey.End)]
    [InlineData(Key.Delete, EditingKey.Delete)]
    [InlineData(Key.Backspace, EditingKey.Backspace)]
    public void HeldEditingKey_RepeatsAfterTheDelay_NotOnThePress(Key held, EditingKey expected)
    {
        HeldEditingKey repeat = new();
        bool[] down = new bool[512];
        down[(int)held] = true;
        down[(int)Key.ControlLeft] = true;
        repeat.Step(new KeyboardSnapshot(down, new bool[512]), 0.016f, out _).Should().BeFalse("the press arrives as an event");
        repeat.Step(new KeyboardSnapshot(down, down), 0.3f, out _).Should().BeFalse();

        repeat.Step(new KeyboardSnapshot(down, down), 0.1f, out EditingKeyPress press).Should().BeTrue();

        press.Should().Be(new EditingKeyPress(expected, Control: true));
        repeat.Step(new KeyboardSnapshot(new bool[512], down), 1f, out _).Should().BeFalse("a released key repeats no more");
    }

    [Fact]
    public void Blink_StandsLitWhileKeysArePressed_AndNeverBlinksWithReduceMotion()
    {
        ChatCaretBlink blink = new();
        blink.Step(0.6f, keysTaken: 0);
        blink.IsLit(reduceMotion: false).Should().BeFalse();
        blink.IsLit(reduceMotion: true).Should().BeTrue();

        for (int key = 1; key <= 5; key++)
        {
            blink.Step(0.4f, key);
            blink.IsLit(reduceMotion: false).Should().BeTrue();
        }

        blink.Step(0.6f, keysTaken: 5);
        blink.IsLit(reduceMotion: false).Should().BeFalse("without a key it blinks again");
    }

    [Theory]
    [InlineData(40, 10)]
    [InlineData(20, 10)]
    public void Window_OfALongLine_HoldsTheCaret(int caret, int room)
    {
        string text = new string('a', 20) + new string('b', 20);
        ChatLineWindow window = new(static piece => piece.Length);
        object font = new();

        window.Fit(text, text.Length, room, font);
        (window.Start, window.End).Should().Be((30, 40), "at the end the line shows its tail");
        window.Fit(text, caret, room, font);

        window.Start.Should().BeLessThanOrEqualTo(caret);
        window.End.Should().BeGreaterThanOrEqualTo(caret);
        (window.End - window.Start).Should().Be(room);
    }

    [Fact]
    public void Window_MovesOnlyWhenTheCaretLeavesIt()
    {
        string text = new('a', 40);
        ChatLineWindow window = new(static piece => piece.Length);
        object font = new();
        window.Fit(text, 40, 10, font);

        window.Fit(text, 32, 10, font);
        window.Start.Should().Be(30);
        window.Fit(text, 29, 10, font);
        window.Start.Should().Be(27, "a little of the line shows before the caret");
        window.Fit(text, 38, 10, font);
        window.Start.Should().Be(28);
        window.Fit(text, 0, 10, font);
        (window.Start, window.End).Should().Be((0, 10));
    }

    private static (ChatPanelState State, ChatDraft Draft) Open(string line)
    {
        (string text, int caret) = Split(line);
        ChatPanelState state = new();
        state.RestoreInput(text);
        _ = state.InputLine.Press(new EditingKeyPress(EditingKey.Home));
        while (state.Draft.Caret < caret)
        {
            _ = state.InputLine.Press(new EditingKeyPress(EditingKey.Right));
        }

        state.Draft.Caret.Should().Be(caret, "the caret of the test line stands between two letters");
        return (state, state.Draft);
    }

    private static (string Text, int Caret) Split(string line)
    {
        int caret = line.IndexOf('|', StringComparison.Ordinal);
        return (line.Remove(caret, 1), caret);
    }

    private static string Show(ChatDraft draft) => draft.Text.Insert(draft.Caret, "|");
}
