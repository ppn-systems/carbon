// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Controls.Text;

/// <summary>Letter filters of the text fields.</summary>
public static class TextLetters
{
    /// <summary>ASCII letters and digits, letters in upper case: a guild tag.</summary>
    public static bool AsciiUpperAndDigits(char typed, out char accepted)
    {
        accepted = char.ToUpperInvariant(typed);
        return char.IsAsciiLetterOrDigit(typed);
    }

    /// <summary>ASCII digits: an amount of gold.</summary>
    public static bool Digits(char typed, out char accepted)
    {
        accepted = typed;
        return char.IsAsciiDigit(typed);
    }
}
