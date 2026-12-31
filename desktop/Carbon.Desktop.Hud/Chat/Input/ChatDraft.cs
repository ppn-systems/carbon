// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Ui.Controls.Text;

namespace Carbon.Desktop.Hud.Chat.Input;

/// <summary>
/// The line being typed and its caret: composing, the limit, deleting and moving by letter. The caret always stands
/// between two letters.
/// </summary>
internal sealed class ChatDraft
{
    /// <summary>Gets the typed text.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>Gets where the caret stands, as an index into <see cref="Text"/>.</summary>
    public int Caret { get; private set; }

    /// <summary>
    /// Gets how many letters are left, from <see cref="ChatInputLimit.WarnWithin"/> before the limit; <see langword="null"/>
    /// while there is room to spare or nothing is typed. Below zero for a line put back that is too long to send.
    /// </summary>
    public int? LettersLeft
    {
        get
        {
            int left = ChatInputLimit.MaxLength(this.Text) - this.Text.Length;
            return left <= ChatInputLimit.WarnWithin ? left : null;
        }
    }

    /// <summary>Types a character at the caret (IME commits arrive as characters too); control characters are ignored.</summary>
    /// <returns><see langword="true"/> when the text changed.</returns>
    public bool Insert(char ch)
    {
        // Half a surrogate pair is never left alone: the first half needs room for both, the second needs the first.
        if (char.IsControl(ch) || (char.IsLowSurrogate(ch) && (this.Caret == 0 || !char.IsHighSurrogate(this.Text[this.Caret - 1]))))
        {
            return false;
        }

        string before = string.Concat(this.Text.AsSpan(0, this.Caret), new ReadOnlySpan<char>(in ch));
        string text = string.Concat(before, this.Text.AsSpan(this.Caret));
        int caret = before.Length;

        // Vietnamese typed as base letter + combining marks becomes the precomposed letter the font draws.
        if (IsNormalizable(text) && !text.IsNormalized(NormalizationForm.FormC))
        {
            text = text.Normalize(NormalizationForm.FormC);
            caret = LetterBoundaries.AtOrAfter(text, before.Normalize(NormalizationForm.FormC).Length);
        }

        // The limit is of the whole line as it would read: a mark that composes into a letter adds no length.
        int needed = text.Length + (char.IsHighSurrogate(ch) ? 1 : 0);
        if (needed > ChatInputLimit.MaxLength(text))
        {
            return false;
        }

        this.Set(text, caret);
        return true;
    }

    /// <summary>Deletes the letter before the caret.</summary>
    /// <returns><see langword="true"/> when the text changed.</returns>
    public bool EraseBefore() => this.Erase(LetterBoundaries.Before(this.Text, this.Caret), this.Caret);

    /// <summary>Deletes the letter after the caret.</summary>
    /// <returns><see langword="true"/> when the text changed.</returns>
    public bool EraseAfter() => this.Erase(this.Caret, LetterBoundaries.After(this.Text, this.Caret));

    /// <summary>Moves the caret back a letter, or to the start of the word before it.</summary>
    public void MoveLeft(bool byWord) => this.MoveTo(byWord ? ChatWords.StartBefore(this.Text, this.Caret) : LetterBoundaries.Before(this.Text, this.Caret));

    /// <summary>Moves the caret on a letter, or to the start of the next word.</summary>
    public void MoveRight(bool byWord) => this.MoveTo(byWord ? ChatWords.StartAfter(this.Text, this.Caret) : LetterBoundaries.After(this.Text, this.Caret));

    /// <summary>Moves the caret to the start of the line.</summary>
    public void MoveHome() => this.MoveTo(0);

    /// <summary>Moves the caret to the end of the line.</summary>
    public void MoveEnd() => this.MoveTo(this.Text.Length);

    /// <summary>Replaces the text, cut at the limit; the caret goes to the end.</summary>
    public void Replace(string text)
    {
        string safe = text ?? string.Empty;
        int limit = ChatInputLimit.MaxLength(safe);
        this.Restore(safe.Length > limit ? safe[..limit] : safe);
    }

    /// <summary>
    /// Takes an edited line with its caret, or nothing of it when it does not fit: no text of the line is cut in silence.
    /// A space after the caret at the end of the line is the only thing left out to make it fit.
    /// </summary>
    /// <returns><see langword="true"/> when the line was taken.</returns>
    public bool TryReplace(string text, int caret)
    {
        int limit = ChatInputLimit.MaxLength(text);
        if (text.Length == limit + 1 && caret == text.Length && text[^1] == ' ')
        {
            text = text[..^1];
            caret--;
        }

        if (text.Length > limit)
        {
            return false;
        }

        this.Set(text, LetterBoundaries.AtOrAfter(text, caret));
        return true;
    }

    /// <summary>Puts a line back as it was, also one too long to send; the caret goes to the end.</summary>
    public void Restore(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        this.Set(text, text.Length);
    }

    /// <summary>Drops the text.</summary>
    public void Clear() => this.Set(string.Empty, 0);

    private bool Erase(int start, int end)
    {
        if (start >= end)
        {
            return false;
        }

        string text = this.Text.Remove(start, end - start);

        // What is left around the gap can join into one letter.
        this.Set(text, LetterBoundaries.AtOrAfter(text, start));
        return true;
    }

    private void MoveTo(int caret) => this.Caret = LetterBoundaries.AtOrAfter(this.Text, caret);

    private void Set(string text, int caret)
    {
        this.Text = text;
        this.Caret = caret;
    }

    // Normalization refuses lone surrogates.
    private static bool IsNormalizable(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(text[i]))
            {
                return false;
            }
        }

        return true;
    }
}
