// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Text;

namespace Carbon.Application.Commands.Audit;

/// <summary>Text a player typed, made safe to put in a log line.</summary>
public static class LogText
{
    /// <summary>Writes control, format and line separator characters as <c>\uXXXX</c>, so typed text cannot start a line of its own.</summary>
    public static string Escape(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        StringBuilder? escaped = null;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            bool unsafeChar = char.GetUnicodeCategory(c)
                is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
            if (unsafeChar)
            {
                escaped ??= new StringBuilder(text, 0, i, text.Length + 16);
                _ = escaped.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
            }
            else
            {
                _ = escaped?.Append(c);
            }
        }

        return escaped?.ToString() ?? text;
    }
}
