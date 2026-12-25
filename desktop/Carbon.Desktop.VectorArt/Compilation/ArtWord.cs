// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>
/// Reads a word of a document as a member of <typeparamref name="TEnum"/>. The word is the member's name in lower_snake,
/// and no other spelling of it.
/// </summary>
internal static class ArtWord<TEnum>
    where TEnum : struct, Enum
{
    private static readonly (string Word, TEnum Value)[] s_words = Words();

    /// <summary>Returns the member <paramref name="word"/> names.</summary>
    /// <param name="word">The document's word.</param>
    /// <param name="kind">The kind of the document, for the refusal.</param>
    /// <param name="id">The document's id, for the refusal.</param>
    /// <param name="field">The field that holds the word, for the refusal.</param>
    /// <param name="filePath">The document, for the refusal.</param>
    /// <param name="unwritten">A member a document says by leaving the word out, so it has no word.</param>
    /// <exception cref="InvalidDataException">No member has that word.</exception>
    public static TEnum Read(string word, ArtKind kind, string id, string field, string filePath, TEnum? unwritten = null)
    {
        foreach ((string known, TEnum value) in s_words)
        {
            if (string.Equals(known, word, StringComparison.Ordinal) && !IsSame(value, unwritten))
            {
                return value;
            }
        }

        List<string> allowed = [];
        foreach ((string known, TEnum value) in s_words)
        {
            if (!IsSame(value, unwritten))
            {
                allowed.Add(known);
            }
        }

        throw new InvalidDataException($"{kind} '{id}' {field} '{word}' is none of {string.Join(", ", allowed)} in {filePath}");
    }

    private static bool IsSame(TEnum value, TEnum? other) =>
        other is { } member && EqualityComparer<TEnum>.Default.Equals(value, member);

    private static (string Word, TEnum Value)[] Words()
    {
        TEnum[] values = Enum.GetValues<TEnum>();
        (string Word, TEnum Value)[] words = new (string, TEnum)[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            words[i] = (LowerSnake(values[i].ToString()), values[i]);
        }

        return words;
    }

    private static string LowerSnake(string pascal)
    {
        StringBuilder builder = new(pascal.Length + 4);
        for (int i = 0; i < pascal.Length; i++)
        {
            if (char.IsUpper(pascal[i]) && i > 0)
            {
                _ = builder.Append('_');
            }

            _ = builder.Append(char.ToLowerInvariant(pascal[i]));
        }

        return builder.ToString();
    }
}
