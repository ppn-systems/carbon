// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Text;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The letters of the line being typed: composing, the limit and deleting by grapheme.</summary>
internal sealed class ChatDraft
{
    private readonly StringBuilder _letters = new(ChatLimits.MaxCommandLength);

    /// <summary>Gets the typed text.</summary>
    public string Text { get; private set; } = string.Empty;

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

    /// <summary>Appends a typed character (IME commits arrive as characters too); control characters are ignored.</summary>
    /// <returns><see langword="true"/> when the text changed.</returns>
    public bool Append(char ch)
    {
        if (char.IsControl(ch) || _letters.Length >= ChatLimits.MaxCommandLength)
        {
            return false;
        }

        _ = _letters.Append(ch);

        // Vietnamese typed as base letter + combining marks becomes the precomposed letter the font draws.
        string text = _letters.ToString();
        if (!char.IsSurrogate(ch) && IsNormalizable(text) && !text.IsNormalized(NormalizationForm.FormC))
        {
            text = text.Normalize(NormalizationForm.FormC);
            _ = _letters.Clear().Append(text);
        }

        // The limit is of the line as it would read: a mark that composes into the last letter adds no length.
        if (text.Length > ChatInputLimit.MaxLength(text))
        {
            _ = _letters.Clear().Append(this.Text);
            return false;
        }

        this.Text = text;
        return true;
    }

    /// <summary>Deletes the last typed letter (a whole text element: a letter with its marks, or a surrogate pair).</summary>
    /// <returns><see langword="true"/> when the text changed.</returns>
    public bool RemoveLast()
    {
        if (_letters.Length == 0)
        {
            return false;
        }

        int lastStart = 0;
        TextElementEnumerator elements = StringInfo.GetTextElementEnumerator(this.Text);
        while (elements.MoveNext())
        {
            lastStart = elements.ElementIndex;
        }

        _ = _letters.Remove(lastStart, _letters.Length - lastStart);
        this.Text = _letters.ToString();
        return true;
    }

    /// <summary>Replaces the text, cut at the limit.</summary>
    public void Replace(string text)
    {
        string safe = text ?? string.Empty;
        int limit = ChatInputLimit.MaxLength(safe);
        this.Restore(safe.Length > limit ? safe[..limit] : safe);
    }

    /// <summary>Puts a line back as it was, also one too long to send.</summary>
    public void Restore(string text)
    {
        _ = _letters.Clear().Append(text);
        this.Text = _letters.ToString();
    }

    /// <summary>Drops the text.</summary>
    public void Clear()
    {
        _ = _letters.Clear();
        this.Text = string.Empty;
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
