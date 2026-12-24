// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;

namespace Carbon.Application.Chat;

/// <summary>
/// Masks listed words with asterisks (ADR-058): whole words only (a listed word inside a longer word is left alone),
/// case-insensitive, compared after Unicode NFC so Vietnamese diacritics match however they were typed.
/// </summary>
public sealed class ChatProfanityMask
{
    private readonly string[] _words;

    /// <summary>Initializes a new instance of the <see cref="ChatProfanityMask"/> class.</summary>
    /// <param name="words">The words to mask.</param>
    public ChatProfanityMask(IReadOnlyList<string> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        List<string> list = new(words.Count);
        for (int i = 0; i < words.Count; i++)
        {
            string w = words[i].Trim().Normalize(NormalizationForm.FormC);
            if (w.Length > 0)
            {
                list.Add(w);
            }
        }

        // Longest first, so a longer listed phrase wins over a shorter word inside it.
        list.Sort(static (a, b) => b.Length.CompareTo(a.Length));
        _words = [.. list];
    }

    /// <summary>Gets the number of listed words.</summary>
    public int Count => _words.Length;

    /// <summary>Returns <paramref name="text"/> with every listed word replaced by asterisks of the same length.</summary>
    /// <param name="text">Cleaned (NFC) text.</param>
    /// <returns>The masked text, or <paramref name="text"/> itself when nothing matched.</returns>
    public string Apply(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        char[]? masked = null;
        for (int w = 0; w < _words.Length; w++)
        {
            string word = _words[w];
            int start = 0;
            while (start <= text.Length - word.Length)
            {
                int at = text.IndexOf(word, start, StringComparison.OrdinalIgnoreCase);
                if (at < 0)
                {
                    break;
                }

                int end = at + word.Length;
                bool wholeWord = (at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end]));
                if (wholeWord)
                {
                    masked ??= text.ToCharArray();
                    for (int i = at; i < end; i++)
                    {
                        if (!char.IsWhiteSpace(masked[i]))
                        {
                            masked[i] = '*';
                        }
                    }
                }

                start = at + 1;
            }
        }

        return masked is null ? text : new string(masked);
    }
}
