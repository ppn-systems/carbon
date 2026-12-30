// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text;

namespace Carbon.Desktop.Ui.Controls.Text;

/// <summary>
/// The text of one field: composed input (NFC), a length limit, deleting whole letters and the caret's blink. Drawing is
/// <see cref="UiTextField"/>'s.
/// </summary>
public sealed class TextFieldBuffer(int maxLength, TextLetterFilter? filter = null)
{
    private const float BlinkPeriod = 1f;
    private const float BlinkShown = 0.52f;

    private readonly StringBuilder _buffer = new(Math.Max(16, maxLength));
    private string _text = string.Empty;
    private float _caretTimer;

    /// <summary>Gets the most letters the field holds.</summary>
    public int MaxLength { get; } = Math.Max(1, maxLength);

    /// <summary>Gets or sets whether typed letters go here.</summary>
    public bool IsFocused { get; set; }

    /// <summary>Gets the text.</summary>
    public string Text => _text;

    /// <summary>Gets a number that changes with the text, so a window knows when to search again.</summary>
    public int Version { get; private set; }

    /// <summary>Raised when typing or deleting changed the text, never by <see cref="SetText"/> or <see cref="Clear"/>.</summary>
    public event Action? Typed;

    /// <summary>Gets whether the blinking caret shows now.</summary>
    public bool CaretShows => this.IsFocused && _caretTimer < BlinkShown;

    /// <summary>Replaces the text, keeping what the field takes.</summary>
    public void SetText(string? value)
    {
        _ = _buffer.Clear();
        if (!string.IsNullOrEmpty(value))
        {
            // Composing refuses half a surrogate pair, so surrogates go before it.
            string normalized = Compose(WithoutSurrogates(value));
            for (int i = 0; i < normalized.Length && _buffer.Length < this.MaxLength; i++)
            {
                if (this.Accepts(normalized[i], out char accepted))
                {
                    _ = _buffer.Append(accepted);
                }
            }
        }

        this.Publish(_buffer.ToString());
    }

    /// <summary>Empties the field.</summary>
    public void Clear()
    {
        _ = _buffer.Clear();
        this.Publish(string.Empty);
    }

    /// <summary>Advances the caret's blink.</summary>
    public void Step(float dt) => _caretTimer = this.IsFocused ? (_caretTimer + Math.Max(0f, dt)) % BlinkPeriod : 0f;

    /// <summary>Appends a typed letter; returns whether the text changed.</summary>
    public bool AppendChar(char ch)
    {
        if (!this.IsFocused || !this.Accepts(ch, out char accepted))
        {
            return false;
        }

        // A combining accent at the limit is taken when composing folds it back within the limit.
        string composed = Compose(_text + accepted);
        if (composed.Length > this.MaxLength)
        {
            return false;
        }

        _ = _buffer.Clear().Append(composed);
        _caretTimer = 0f;
        this.Publish(composed);
        this.Typed?.Invoke();
        return true;
    }

    /// <summary>Deletes the last whole letter; returns whether the text changed.</summary>
    public bool Backspace()
    {
        if (!this.IsFocused || _buffer.Length == 0)
        {
            return false;
        }

        _buffer.Length = LetterBoundaries.Before(_text, _text.Length);
        _caretTimer = 0f;
        this.Publish(_buffer.ToString());
        this.Typed?.Invoke();
        return true;
    }

    private static string Compose(string value) => value.IsNormalized(NormalizationForm.FormC) ? value : value.Normalize(NormalizationForm.FormC);

    private static string WithoutSurrogates(string value)
    {
        StringBuilder kept = new(value.Length);
        foreach (char ch in value)
        {
            if (!char.IsSurrogate(ch))
            {
                _ = kept.Append(ch);
            }
        }

        return kept.ToString();
    }

    private bool Accepts(char typed, out char accepted)
    {
        accepted = typed;
        return !char.IsControl(typed) && !char.IsSurrogate(typed) && (filter is null || filter(typed, out accepted));
    }

    private void Publish(string text)
    {
        _text = text;
        this.Version++;
    }
}
